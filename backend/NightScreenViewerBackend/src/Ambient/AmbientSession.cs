using System.Runtime.InteropServices;
using SharpGen.Runtime;

namespace NightScreenViewerBackend;

public sealed record AmbientTarget(IntPtr Window, Side Side, Effect Effect);

/// <summary>
/// 在独立线程上抓取主屏并渲染到各个氛围遮罩。没有目标时线程自动结束，不占资源。
/// </summary>
internal sealed class AmbientSession(MessageWriter output)
{
    private const int FrameMs = 33;
    private const int RetryMs = 500;
    private const float Smoothing = 0.25f; // 每帧向新画面靠近的比例，避免闪烁

    private sealed record Job(string DeviceName, AmbientTarget[] Targets, float Brightness);

    private readonly object _gate = new();
    private volatile Job? _job;
    private Thread? _thread;

    public void Update(string? deviceName, AmbientTarget[] targets, float brightness)
    {
        lock (_gate)
        {
            _job = deviceName is null || targets.Length == 0 ? null : new Job(deviceName, targets, brightness);
            if (_job is not null && _thread is null)
            {
                _thread = new Thread(Run) { IsBackground = true, Name = "ambient" };
                _thread.Start();
            }
        }
    }

    private void Run()
    {
        bool reported = false;
        while (true)
        {
            if (_job is not { } job)
            {
                lock (_gate)
                {
                    if (_job is not null)
                        continue;
                    _thread = null;
                    return;
                }
            }
            try
            {
                RenderLoop(job.DeviceName, () => reported = false);
            }
            catch (Exception ex) when (ex is SharpGenException or COMException or InvalidOperationException)
            {
                // 分辨率切换、UAC、锁屏都会让抓屏失效，稍等后重建；持续失败只提示一次
                if (!reported && !IsTransient(ex))
                {
                    reported = true;
                    output.Error($"Screen capture failed: {ex.Message}");
                }
                Thread.Sleep(RetryMs);
            }
        }
    }

    private static bool IsTransient(Exception ex) =>
        ex.HResult == Vortice.DXGI.ResultCode.AccessLost.Code || ex.HResult == Result.AccessDenied.Code;

    private void RenderLoop(string deviceName, Action onFrame)
    {
        using var capture = new ScreenCapture(deviceName);
        int width = capture.Width, height = capture.Height;
        var current = new float[width * height * 3];
        var pixels = new byte[width * height * 4];
        var surfaces = new Dictionary<IntPtr, AmbientSurface>();
        float[]? latest = null; // 未模糊的最新画面，切换效果时用来重新模糊
        float[]? wanted = null;
        int radius = 0;
        try
        {
            while (_job is { } job && job.DeviceName == deviceName)
            {
                long started = Environment.TickCount64;

                var frame = capture.TryGetFrame(FrameMs);
                if (frame is not null)
                {
                    latest = frame;
                    onFrame();
                }

                // 切换效果的过渡期间，当前效果的遮罩排在正在淡出的旧遮罩之前
                int newRadius = AmbientImage.BlurRadius(job.Targets[0].Effect);
                if (latest is not null && (frame is not null || newRadius != radius))
                {
                    radius = newRadius;
                    bool first = wanted is null;
                    wanted = (float[])latest.Clone();
                    AmbientImage.Blur(wanted, width, height, radius);
                    if (first)
                        wanted.CopyTo(current, 0); // 第一帧直接显示
                }

                foreach (var stale in surfaces.Keys.Except(job.Targets.Select(t => t.Window)).ToList())
                {
                    surfaces.Remove(stale, out var surface);
                    surface!.Dispose();
                }

                if (wanted is not null)
                {
                    for (int i = 0; i < current.Length; i++)
                        current[i] += (wanted[i] - current[i]) * Smoothing;

                    foreach (var target in job.Targets.Where(t => NativeMethods.IsWindow(t.Window)))
                    {
                        if (!surfaces.TryGetValue(target.Window, out var surface))
                            surfaces[target.Window] = surface = capture.CreateSurface(target.Window);
                        AmbientImage.Render(
                            target.Effect, target.Side, current, width, height, job.Brightness, pixels);
                        surface.Present(pixels, width * 4);
                    }
                }

                int rest = FrameMs - (int)(Environment.TickCount64 - started);
                if (rest > 0)
                    Thread.Sleep(rest);
            }
        }
        finally
        {
            foreach (var surface in surfaces.Values)
                surface.Dispose();
        }
    }
}
