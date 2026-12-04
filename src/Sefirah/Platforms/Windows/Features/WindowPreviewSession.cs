using System.Runtime.InteropServices;
using System.Text;

namespace Sefirah.Platforms.Windows.Features;

internal sealed class WindowPreviewSession
{
    internal sealed record Candidate(nint Handle, uint ProcessId, uint ThreadId, string Title)
    {
        public override string ToString() => Title;

        public bool Exists() =>
            GetWindowThreadProcessId(Handle, out uint processId) == ThreadId && processId == ProcessId;
    }

    private readonly Candidate source;
    private readonly Placement originalPlacement;
    private nint thumbnail;
    private bool placementChanged;

    public WindowPreviewSession(Candidate source, nint previewHandle = 0)
    {
        this.source = source;
        if (!source.Exists() || IsIconic(source.Handle) || IsHungAppWindow(source.Handle))
            throw new InvalidOperationException("The selected window is unavailable.");

        originalPlacement = new Placement { Length = Marshal.SizeOf<Placement>() };
        Check(GetWindowPlacement(source.Handle, ref originalPlacement));
        if (previewHandle != 0)
            Marshal.ThrowExceptionForHR(DwmRegisterThumbnail(previewHandle, source.Handle, out thumbnail));
    }

    public bool IsAvailable => source.Exists() && !IsIconic(source.Handle) && IsWindowVisible(source.Handle);

    public static IReadOnlyList<Candidate> FindWindows()
    {
        var windows = new List<Candidate>();
        nint shell = GetShellWindow();
        Check(EnumWindows((handle, _) =>
        {
            if (handle == shell || !IsWindowVisible(handle) || IsIconic(handle) || IsHungAppWindow(handle))
                return true;

            uint threadId = GetWindowThreadProcessId(handle, out uint processId);
            if (threadId == 0 || processId == Environment.ProcessId)
                return true;
            if (DwmGetWindowAttribute(handle, 14 /* DWMWA_CLOAKED */, out int cloaked, sizeof(int)) == 0 && cloaked != 0)
                return true;

            var title = new StringBuilder(512);
            if (GetWindowText(handle, title, title.Capacity) > 0)
                windows.Add(new Candidate(handle, processId, threadId, title.ToString()));
            return true;
        }, 0));
        return windows.OrderBy(window => window.Title, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    public void Fit(bool landscape)
    {
        nint handle = source.Handle;
        if (!IsAvailable || IsHungAppWindow(handle))
            throw new InvalidOperationException("Restore the selected window before resizing it.");

        var monitor = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        Check(GetMonitorInfo(MonitorFromWindow(handle, 2 /* nearest */), ref monitor));
        Rect work = monitor.Work;
        uint dpi = GetDpiForWindow(handle);
        Check(dpi != 0);
        int width = Math.Min(work.Right - work.Left, (int)Math.Round((landscape ? 850 : 480) * dpi / 96.0));
        int height = Math.Min(work.Bottom - work.Top, (int)Math.Round((landscape ? 480 : 850) * dpi / 96.0));

        var current = new Placement { Length = Marshal.SizeOf<Placement>() };
        Check(GetWindowPlacement(handle, ref current));
        if (current.ShowCommand == 3 /* maximized */)
        {
            current.ShowCommand = 4; // Restore to normal size without activation.
            Check(SetWindowPlacement(handle, ref current));
            placementChanged = true;
        }

        Check(GetWindowRect(handle, out Rect bounds));
        int x = Math.Clamp(bounds.Left, work.Left, work.Right - width);
        int y = Math.Clamp(bounds.Top, work.Top, work.Bottom - height);
        Check(SetWindowPos(handle, 0, x, y, width, height, 0x0014 /* NOZORDER | NOACTIVATE */));
        placementChanged = true;
    }

    public void UpdatePreview(int left, int top, int availableWidth, int availableHeight)
    {
        var properties = new ThumbnailProperties { Flags = 0x8 /* VISIBLE */ };
        if (IsAvailable && availableWidth > 0 && availableHeight > 0)
        {
            Marshal.ThrowExceptionForHR(DwmQueryThumbnailSourceSize(thumbnail, out Size size));
            if (size.Width > 0 && size.Height > 0)
            {
                double scale = Math.Min((double)availableWidth / size.Width, (double)availableHeight / size.Height);
                int width = (int)Math.Round(size.Width * scale);
                int height = (int)Math.Round(size.Height * scale);
                int x = left + (availableWidth - width) / 2;
                int y = top + (availableHeight - height) / 2;
                properties.Flags |= 0x1; // RECTDESTINATION
                properties.Visible = true;
                properties.Destination = new Rect { Left = x, Top = y, Right = x + width, Bottom = y + height };
            }
        }
        Marshal.ThrowExceptionForHR(DwmUpdateThumbnailProperties(thumbnail, ref properties));
    }

    public void Close()
    {
        if (placementChanged && source.Exists())
        {
            var placement = originalPlacement;
            Check(SetWindowPlacement(source.Handle, ref placement));
            placementChanged = false;
        }

        if (thumbnail != 0)
        {
            DwmUnregisterThumbnail(thumbnail);
            thumbnail = 0;
        }
    }

    private static void Check(bool succeeded)
    {
        if (!succeeded)
            throw new Win32Exception(Marshal.GetLastWin32Error());
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    private struct Point { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)]
    private struct Size { public int Width, Height; }
    [StructLayout(LayoutKind.Sequential)]
    private struct Placement
    {
        public int Length, Flags, ShowCommand;
        public Point MinimumPosition, MaximumPosition;
        public Rect NormalPosition;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public Rect Monitor, Work;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ThumbnailProperties
    {
        public uint Flags;
        public Rect Destination, Source;
        public byte Opacity;
        [MarshalAs(UnmanagedType.Bool)] public bool Visible;
        [MarshalAs(UnmanagedType.Bool)] public bool SourceClientAreaOnly;
    }

    private delegate bool EnumWindowsCallback(nint handle, nint parameter);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool EnumWindows(EnumWindowsCallback callback, nint parameter);
    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(nint handle);
    [DllImport("user32.dll")]
    private static extern nint GetShellWindow();
    [DllImport("user32.dll")]
    private static extern bool IsIconic(nint handle);
    [DllImport("user32.dll")]
    private static extern bool IsHungAppWindow(nint handle);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(nint handle, StringBuilder title, int capacity);
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint handle, out uint processId);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetWindowPlacement(nint handle, ref Placement placement);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPlacement(nint handle, ref Placement placement);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetWindowRect(nint handle, out Rect rect);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(nint handle, nint insertAfter, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetDpiForWindow(nint handle);
    [DllImport("user32.dll")]
    private static extern nint MonitorFromWindow(nint handle, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);
    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(nint handle, uint attribute, out int value, int size);
    [DllImport("dwmapi.dll")]
    private static extern int DwmRegisterThumbnail(nint destination, nint source, out nint thumbnail);
    [DllImport("dwmapi.dll")]
    private static extern int DwmUnregisterThumbnail(nint thumbnail);
    [DllImport("dwmapi.dll")]
    private static extern int DwmQueryThumbnailSourceSize(nint thumbnail, out Size size);
    [DllImport("dwmapi.dll")]
    private static extern int DwmUpdateThumbnailProperties(nint thumbnail, ref ThumbnailProperties properties);
}
