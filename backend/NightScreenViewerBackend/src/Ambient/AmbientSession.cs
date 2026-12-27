using System.Runtime.InteropServices;
using SharpGen.Runtime;

namespace NightScreenViewerBackend;

public sealed record AmbientTarget(IntPtr Window, Side Side, Effect Effect);

/// <param name="FadeMs">光从全黑到完全亮起的时间。</param>
public sealed record AmbientLook(float Brightness, int MirrorBlur, int FadeMs);

/// <summary>
/// 在独立线程上抓取主屏并渲染到各个氛围遮罩。没有目标时线程自动结束，不占资源。
/// </summary>
internal sealed class AmbientSession(MessageWriter output)
{
    private const int FrameMs = 40; // 25 fps，重度模糊的光效看不出与更高帧率的区别
    private const int RisingFrameMs = 16; // 光亮起的过程中用更高帧率，保持平滑
    private const int IdleWaitMs = 250; // 画面静止时的等待时间，有新画面会立即唤醒
    private const float Settled = 0.4f; // 与目标相差不到半个灰阶即视为静止
    private const int RetryMs = 500;
    private const float Smoothing = 0.3f; // 每帧向新画面靠近的比例，避免闪烁

    private sealed record Job(string DeviceName, AmbientTarget[] Targets, AmbientLook Look);

    private readonly object _gate = new();
    private volatile Job? _job;
    private Thread? _thread;

    public void Update(string? deviceName, AmbientTarget[] targets, AmbientLook look)
    {
        lock (_gate)
        {
            _job = deviceName is null || targets.Length == 0 ? null : new Job(deviceName, targets, look);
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
                    output.Error($"Screen capture failed: {ex.Message}", "capture");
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
        var temp = new float[current.Length];
        var pixels = new byte[width * height * 4];
        var surfaces = new Dictionary<IntPtr, (AmbientSurface Surface, long ShownAt)>();
        float[]? latest = null; // 未模糊的最新画面，切换效果时用来重新模糊
        float[]? wanted = null;
        int radius = 0;
        bool settled = false;
        Job? drawn = null;
        try
        {
            while (_job is { } job && job.DeviceName == deviceName)
            {
                long started = Environment.TickCount64;

                var frame = capture.TryGetFrame(settled && job == drawn ? IdleWaitMs : 0);
                if (frame is not null)
                {
                    latest = frame;
                    onFrame();
                }

                // 切换效果的过渡期间，当前效果的遮罩排在正在淡出的旧遮罩之前
                int newRadius = AmbientImage.BlurRadius(job.Targets[0].Effect, job.Look.MirrorBlur);
                if (latest is not null && (frame is not null || newRadius != radius))
                {
                    radius = newRadius;
                    bool first = wanted is null;
                    wanted ??= new float[latest.Length];
                    latest.CopyTo(wanted, 0);
                    AmbientImage.Blur(wanted, temp, width, height, radius);
                    if (first)
                        wanted.CopyTo(current, 0); // 第一帧直接显示
                    settled = false;
                }

                if (job != drawn)
                {
                    foreach (var stale in surfaces.Keys.Except(job.Targets.Select(t => t.Window)).ToList())
                    {
                        surfaces.Remove(stale, out var entry);
                        entry.Surface.Dispose();
                    }
                }

                bool rising = false;
                // 画面和设置都没变时什么都不用画
                if (wanted is not null && !(settled && job == drawn))
                {
                    settled = true;
                    for (int i = 0; i < current.Length; i++)
                    {
                        float delta = wanted[i] - current[i];
                        current[i] += delta * Smoothing;
                        settled &= Math.Abs(delta) < Settled;
                    }
                    drawn = job;

                    foreach (var target in job.Targets.Where(t => NativeMethods.IsWindow(t.Window)))
                    {
                        if (!surfaces.TryGetValue(target.Window, out var entry))
                            surfaces[target.Window] = entry = (capture.CreateSurface(target.Window), started);
                        // 抓屏需要一点时间才有第一帧，此时遮罩已经变暗，所以让光从黑暗中渐渐亮起
                        long age = started - entry.ShownAt;
                        bool lit = age >= job.Look.FadeMs;
                        float light = lit ? 1 : (float)Easing.Interpolate(0, 1, (double)age / job.Look.FadeMs);
                        rising |= !lit;
                        AmbientImage.Render(
                            target.Effect, target.Side, current, width, height, job.Look.Brightness * light, pixels);
                        entry.Surface.Present(pixels, width * 4);
                    }
                    settled &= !rising;
                }

                int rest = (rising ? RisingFrameMs : FrameMs) - (int)(Environment.TickCount64 - started);
                if (rest > 0)
                    Thread.Sleep(rest);
            }
        }
        finally
        {
            foreach (var entry in surfaces.Values)
                entry.Surface.Dispose();
        }
    }
}
