using Microsoft.UI.Dispatching;
using Sefirah.Data.Models;

namespace Sefirah.Platforms.Windows.Features;

// Session state and commands are serialized on the main window dispatcher.
internal static class PcWindowControl
{
    private static readonly Dictionary<PairedDevice, Catalog> catalogs = [];
    private static ControlSession? activeSession;
    private static DispatcherQueueTimer? timer;
    private static bool capturing;

    private static bool IsAuthorized(PairedDevice device) =>
        device.IsConnected && device.Certificate is { Length: > 0 } &&
        device.AllowPcWindowControl &&
        Ioc.Default.GetRequiredService<IDeviceManager>().FindDeviceById(device.Id) == device;

    public static async Task HandleAsync(PairedDevice device, PcWindowRequest request)
    {
        if (!Guid.TryParseExact(request.RequestId, "N", out _))
            return;

        var reply = new PcWindowReply { RequestId = request.RequestId };
        try
        {
            await ProcessAsync(device, request, reply);
        }
        catch (Exception error)
        {
            Ioc.Default.GetRequiredService<ILogger<PcWindowRequest>>().LogWarning(error, "PC window control failed");
            reply.Error = "window-unavailable";
        }

        // Re-check after asynchronous capture so revoked devices receive no image.
        if (IsAuthorized(device))
        {
            if (!PcWindowCapture.IsInteractiveDesktop())
                reply = new PcWindowReply { RequestId = request.RequestId, Error = "window-unavailable" };
            device.SendMessage(reply);
        }
        else
            device.SendMessage(new PcWindowReply { RequestId = request.RequestId, Error = "not-authorized" });
    }

    private static async Task ProcessAsync(PairedDevice device, PcWindowRequest request, PcWindowReply reply)
    {
        if (!IsAuthorized(device))
            return;

        if (!PcWindowCapture.IsInteractiveDesktop())
        {
            Revoke(device);
            reply.Error = "window-unavailable";
            return;
        }

        if (request.Operation == "list")
        {
            var windows = WindowPreviewSession.FindWindows().Take(80).ToDictionary(_ => NewId());
            catalogs[device] = new Catalog(Environment.TickCount64 + 60_000, windows);
            EnsureTimer();
            reply.Windows = windows.Select(pair => new PcWindowEntry(pair.Key, pair.Value.Title)).ToList();
            return;
        }

        if (request.Operation == "start")
        {
            reply.Error = Start(device, request, reply);
            return;
        }

        if (activeSession is not { } current || current.Device != device || current.Id != request.SessionId)
        {
            reply.Error = "session-ended";
            return;
        }

        if (request.Operation == "stop")
        {
            Stop();
            return;
        }

        if (current.Deadline <= Environment.TickCount64 || !current.Placement.IsAvailable)
        {
            Stop();
            reply.Error = "window-unavailable";
            return;
        }

        switch (request.Operation)
        {
            case "frame":
                if (capturing || current.NextCapture > Environment.TickCount64)
                {
                    reply.Error = "busy";
                    return;
                }

                current.Deadline = Environment.TickCount64 + 12_000;
                if (current.Landscape != request.Landscape)
                {
                    current.Placement.Fit(request.Landscape);
                    current.Landscape = request.Landscape;
                    current.Latest = current.Previous = null;
                }

                capturing = true;
                current.NextCapture = Environment.TickCount64 + 350;
                try
                {
                    var frame = await Task.Run(() => PcWindowCapture.CaptureAsync(current.Window));
                    if (activeSession != current || !IsAuthorized(device))
                    {
                        reply.Error = "session-ended";
                        return;
                    }

                    current.Previous = current.Latest;
                    current.Latest = (NewId(), frame);
                    reply.FrameId = current.Latest.Value.Id;
                    reply.Image = frame.Image;
                }
                finally
                {
                    capturing = false;
                }
                break;

            case "click":
                var target = current.Latest?.Id == request.FrameId ? current.Latest : current.Previous;
                if (target is not { } snapshot || snapshot.Id != request.FrameId ||
                    request.X is not double x || request.Y is not double y ||
                    !PcWindowCapture.TryClick(current.Window, snapshot.Frame, x, y))
                    reply.Error = "click-unavailable";
                break;

            default:
                reply.Error = "unsupported";
                break;
        }
    }

    private static string? Start(PairedDevice device, PcWindowRequest request, PcWindowReply reply)
    {
        if (!catalogs.TryGetValue(device, out var catalog) || catalog.Deadline <= Environment.TickCount64 ||
            request.WindowId is null || !catalog.Windows.TryGetValue(request.WindowId, out var window))
            return "refresh-list";

        if (activeSession is { } active && active.Device != device)
            return "busy";

        if (!WindowPreview.TryClose())
            return "busy";

        Stop();
        var placement = new WindowPreviewSession(window);
        try
        {
            placement.Fit(request.Landscape);
        }
        catch
        {
            placement.Close();
            throw;
        }

        activeSession = new ControlSession(NewId(), device, window, placement, request.Landscape);
        reply.SessionId = activeSession.Id;
        EnsureTimer();
        return null;
    }

    public static void Revoke(PairedDevice device)
    {
        catalogs.Remove(device);
        if (activeSession?.Device == device)
            Stop();
    }

    public static void Stop()
    {
        var current = activeSession;
        activeSession = null;
        try
        {
            current?.Placement.Close();
        }
        catch (Win32Exception error)
        {
            Ioc.Default.GetRequiredService<ILogger<PcWindowRequest>>().LogWarning(error, "Could not restore a PC window");
        }
    }

    private static void EnsureTimer()
    {
        if (timer is not null)
            return;

        timer = App.MainWindow.DispatcherQueue.CreateTimer();
        timer.Interval = TimeSpan.FromSeconds(1);
        timer.Tick += (_, _) =>
        {
            long now = Environment.TickCount64;
            foreach (var (device, catalog) in catalogs.ToArray())
            {
                if (catalog.Deadline <= now || !IsAuthorized(device))
                    catalogs.Remove(device);
            }

            if (activeSession is { } current &&
                (current.Deadline <= now || !IsAuthorized(current.Device) || !current.Placement.IsAvailable ||
                 !PcWindowCapture.IsInteractiveDesktop()))
                Stop();

            if (catalogs.Count == 0 && activeSession is null)
            {
                timer.Stop();
                timer = null;
            }
        };
        timer.Start();
    }

    private static string NewId() => Guid.NewGuid().ToString("N");

    private sealed record Catalog(long Deadline, Dictionary<string, WindowPreviewSession.Candidate> Windows);

    private sealed class ControlSession(
        string id, PairedDevice device, WindowPreviewSession.Candidate window,
        WindowPreviewSession placement, bool landscape)
    {
        public string Id { get; } = id;
        public PairedDevice Device { get; } = device;
        public WindowPreviewSession.Candidate Window { get; } = window;
        public WindowPreviewSession Placement { get; } = placement;
        public bool Landscape { get; set; } = landscape;
        public long NextCapture { get; set; }
        public long Deadline { get; set; } = Environment.TickCount64 + 12_000;
        public (string Id, PcWindowCapture.Frame Frame)? Latest { get; set; }
        public (string Id, PcWindowCapture.Frame Frame)? Previous { get; set; }
    }
}
