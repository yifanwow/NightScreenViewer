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
    private const int FrameMs = 40; // 25 fps，光效看不出与更高帧率的明显区别
    private const int RisingFrameMs = 16; // 光亮起的过程中用更高帧率，保持平滑
    private const int IdleWaitMs = 250; // 画面静止时的等待时间，有新画面会立即唤醒
    private const int RetryMs = 500;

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
        using var renderer = capture.CreateRenderer();
        var surfaces = new Dictionary<IntPtr, (AmbientSurface Surface, long ShownAt)>();
        bool captured = false; // 抓到过画面
        bool prepared = false; // 目标画面可用；改变分辨率后要重新生成
        float sigma = 0;
        int framesLeft = 0; // 还要多少帧才能完全变成目标画面
        bool rising = false;
        Job? drawn = null;
        try
        {
            while (_job is { } job && job.DeviceName == deviceName)
            {
                long started = Environment.TickCount64;

                // 切换效果的过渡期间，当前效果的遮罩排在正在淡出的旧遮罩之前
                var effect = job.Targets[0].Effect;
                var (level, newSigma) = AmbientImage.BlurPlan(effect, job.Look.MirrorBlur, capture.ScreenWidth);
                if (capture.SetLevel(level))
                {
                    renderer.Resize(capture.Width, capture.Height);
                    prepared = false;
                }

                bool idle = framesLeft == 0 && !rising && job == drawn;
                bool changed = capture.TryGetFrame(idle ? IdleWaitMs : 0);
                if (changed)
                {
                    captured = true;
                    onFrame();
                }

                // 画面静止时没有新的一帧，改变模糊或分辨率后用显存里的上一帧重新处理
                float smoothing = AmbientImage.Smoothing(effect, job.Look.MirrorBlur);
                if (captured && (changed || !prepared || newSigma != sigma))
                {
                    sigma = newSigma;
                    renderer.SetPicture(capture.Picture, sigma);
                    if (!prepared)
                        renderer.Approach(1); // 第一帧和改变分辨率后直接显示
                    framesLeft = prepared ? AmbientImage.FramesToSettle(smoothing) : 1;
                    prepared = true;
                }

                if (job != drawn)
                {
                    foreach (var stale in surfaces.Keys.Except(job.Targets.Select(t => t.Window)).ToList())
                    {
                        surfaces.Remove(stale, out var entry);
                        entry.Surface.Dispose();
                    }
                }

                // 画面和设置都没变时什么都不用画
                if (prepared && (framesLeft > 0 || rising || job != drawn))
                {
                    if (framesLeft > 0)
                    {
                        renderer.Approach(smoothing);
                        framesLeft--;
                    }
                    rising = false;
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
                        entry.Surface.Present(capture.Width, capture.Height, view =>
                            renderer.Render(view, target.Effect, target.Side, job.Look.Brightness * light));
                    }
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
