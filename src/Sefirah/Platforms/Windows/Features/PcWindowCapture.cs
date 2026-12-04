using System.Runtime.InteropServices;
using System.Text;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace Sefirah.Platforms.Windows.Features;

internal static class PcWindowCapture
{
    internal readonly record struct Frame(string Image, int Width, int Height);

    public static async Task<Frame> CaptureAsync(WindowPreviewSession.Candidate window)
    {
        var (pixels, width, height) = ReadPixels(window);
        using var stream = new InMemoryRandomAccessStream();
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.JpegEncoderId, stream);
        encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore,
            (uint)width, (uint)height, 96, 96, pixels);
        double scale = Math.Min(1, 960.0 / Math.Max(width, height));
        encoder.BitmapTransform.ScaledWidth = Math.Max(1u, (uint)(width * scale));
        encoder.BitmapTransform.ScaledHeight = Math.Max(1u, (uint)(height * scale));
        await encoder.FlushAsync();

        if (stream.Size > 256 * 1024)
            throw new InvalidOperationException("The window image is too large.");

        using var reader = new DataReader(stream.GetInputStreamAt(0));
        var image = new byte[(int)stream.Size];
        if (await reader.LoadAsync((uint)image.Length) != image.Length)
            throw new IOException("The window image could not be read.");
        reader.ReadBytes(image);
        return new Frame(Convert.ToBase64String(image), width, height);
    }

    public static bool IsInteractiveDesktop()
    {
        var input = OpenInputDesktop(0, false, 1 /* DESKTOP_READOBJECTS */);
        if (input == 0)
            return false;

        try
        {
            var desktop = new StringBuilder(128);
            var threadDesktop = new StringBuilder(128);
            return GetUserObjectInformation(input, 2 /* UOI_NAME */, desktop, 256, out _) &&
                GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()), 2, threadDesktop, 256, out _) &&
                string.Equals(desktop.ToString(), threadDesktop.ToString(), StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            CloseDesktop(input);
        }
    }

    private static (byte[] Pixels, int Width, int Height) ReadPixels(WindowPreviewSession.Candidate window)
    {
        if (!window.Exists() || !GetClientRect(window.Handle, out Rect rect) ||
            rect.Right <= 0 || rect.Bottom <= 0 || (long)rect.Right * rect.Bottom > 8_300_000 ||
            IsHungAppWindow(window.Handle) ||
            (GetWindowDisplayAffinity(window.Handle, out uint affinity) && affinity != 0))
            throw new InvalidOperationException("The selected window is not available for capture.");

        int width = rect.Right;
        int height = rect.Bottom;
        var info = new BitmapInfo
        {
            HeaderSize = (uint)Marshal.SizeOf<BitmapInfo>(),
            Width = width,
            Height = -height,
            Planes = 1,
            BitCount = 32
        };
        nint dc = CreateCompatibleDC(0);
        if (dc == 0)
            throw new Win32Exception();

        nint bitmap = 0;
        nint previous = 0;
        try
        {
            bitmap = CreateDIBSection(dc, ref info, 0, out nint bits, 0, 0);
            if (bitmap == 0 || bits == 0)
                throw new Win32Exception();

            previous = SelectObject(dc, bitmap);
            if (previous == 0 || previous == -1)
                throw new Win32Exception();

            var pixels = new byte[width * height * 4];
            Marshal.Copy(pixels, 0, bits, pixels.Length);

            // Capture the chosen client area only. Never fall back to the desktop.
            if (!PrintWindow(window.Handle, dc, 3 /* PW_CLIENTONLY | PW_RENDERFULLCONTENT */))
                throw new InvalidOperationException("This application does not provide a window image.");

            Marshal.Copy(bits, pixels, 0, pixels.Length);
            return (pixels, width, height);
        }
        finally
        {
            if (previous != 0 && previous != -1)
                SelectObject(dc, previous);
            if (bitmap != 0)
                DeleteObject(bitmap);
            DeleteDC(dc);
        }
    }

    public static bool TryClick(WindowPreviewSession.Candidate window, Frame frame, double x, double y)
    {
        if (!(x >= 0 && x < 1 && y >= 0 && y < 1) || !window.Exists() ||
            !GetClientRect(window.Handle, out Rect rect) ||
            rect.Right != frame.Width || rect.Bottom != frame.Height)
            return false;

        var point = new Point { X = (int)(x * rect.Right), Y = (int)(y * rect.Bottom) };
        nint target = RealChildWindowFromPoint(window.Handle, point);
        if (target == 0 || GetAncestor(target, 2 /* GA_ROOT */) != window.Handle ||
            GetWindowThreadProcessId(target, out uint processId) == 0 || processId != window.ProcessId)
            return false;

        MapWindowPoints(window.Handle, target, ref point, 1);
        nint position = (nint)((point.X & 0xffff) | (point.Y << 16));
        return PostMessage(target, 0x0201 /* WM_LBUTTONDOWN */, 1, position)
            && PostMessage(target, 0x0202 /* WM_LBUTTONUP */, 0, position);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfo
    {
        public uint HeaderSize;
        public int Width, Height;
        public ushort Planes, BitCount;
        public uint Compression, ImageSize;
        public int XPixelsPerMeter, YPixelsPerMeter;
        public uint ColorsUsed, ColorsImportant;
    }

    [DllImport("user32.dll")]
    private static extern nint OpenInputDesktop(uint flags, bool inherit, uint access);
    [DllImport("user32.dll")]
    private static extern bool CloseDesktop(nint desktop);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetUserObjectInformation(nint handle, int index, StringBuilder info, uint length, out uint needed);
    [DllImport("user32.dll")]
    private static extern nint GetThreadDesktop(uint threadId);
    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")]
    private static extern bool GetClientRect(nint hwnd, out Rect rect);
    [DllImport("user32.dll")]
    private static extern bool GetWindowDisplayAffinity(nint hwnd, out uint affinity);
    [DllImport("user32.dll")]
    private static extern bool IsHungAppWindow(nint hwnd);
    [DllImport("user32.dll")]
    private static extern bool PrintWindow(nint hwnd, nint dc, uint flags);
    [DllImport("user32.dll")]
    private static extern nint RealChildWindowFromPoint(nint hwnd, Point point);
    [DllImport("user32.dll")]
    private static extern nint GetAncestor(nint hwnd, uint flags);
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint hwnd, out uint processId);
    [DllImport("user32.dll")]
    private static extern int MapWindowPoints(nint from, nint to, ref Point point, uint count);
    [DllImport("user32.dll", EntryPoint = "PostMessageW")]
    private static extern bool PostMessage(nint hwnd, uint message, nint wParam, nint lParam);
    [DllImport("gdi32.dll")]
    private static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32.dll")]
    private static extern nint CreateDIBSection(nint dc, ref BitmapInfo info, uint usage, out nint bits,
        nint section, uint offset);
    [DllImport("gdi32.dll")]
    private static extern nint SelectObject(nint dc, nint obj);
    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(nint obj);
    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(nint dc);
}
