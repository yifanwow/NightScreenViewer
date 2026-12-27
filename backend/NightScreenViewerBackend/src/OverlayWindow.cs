using System.Diagnostics;
using static NightScreenViewerBackend.NativeMethods;

namespace NightScreenViewerBackend;

/// <summary>
/// 盖住一块副屏的遮罩：点击穿透、不抢焦点、不出现在 Alt+Tab。
/// 用 NativeWindow 而不是 Form，避免 WinForms 在混合 DPI 下自动改尺寸，或改写分层属性。
/// </summary>
internal sealed class OverlayWindow : NativeWindow, IDisposable
{
    private readonly Stopwatch _clock = new();
    private double _from, _to, _current;
    private int _durationMs;
    private byte _alpha;

    public DisplayInfo Display { get; }
    public Effect Effect { get; private set; }
    public bool IsFading => _clock.IsRunning;
    public bool IsGone => !IsFading && _to == 0;

    /// <summary>
    /// 只创建，不显示。新建窗口可能要近 100 毫秒（与窗口大小无关），所以由引擎在空闲时提前创建。
    /// </summary>
    public OverlayWindow(DisplayInfo display)
    {
        Display = display;
        CreateHandle(new CreateParams
        {
            Caption = "NightScreenViewer Overlay",
            X = display.Bounds.X,
            Y = display.Bounds.Y,
            Width = display.Bounds.Width,
            Height = display.Bounds.Height,
            Style = WS_POPUP,
            ExStyle = WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TOPMOST,
        });
        SetLayeredWindowAttributes(Handle, 0, 0, LWA_ALPHA);
    }

    /// <summary>以完全透明的状态显示，随后用 FadeTo 淡入。</summary>
    public void Show(Effect effect)
    {
        Effect = effect;
        SetWindowPos(Handle, HWND_TOPMOST, Display.Bounds.X, Display.Bounds.Y,
            Display.Bounds.Width, Display.Bounds.Height, SWP_NOACTIVATE | SWP_SHOWWINDOW);
    }

    /// <summary>从当前值平滑过渡到目标值；过渡中途可以随时改目标。</summary>
    public void FadeTo(double opacity, int durationMs)
    {
        if (opacity == _to && (IsFading || _current == opacity))
            return;
        _from = _current;
        _to = opacity;
        _durationMs = durationMs;
        _clock.Restart();
        Step();
    }

    public void Step()
    {
        if (!IsFading)
            return;
        double t = _durationMs <= 0 ? 1 : _clock.Elapsed.TotalMilliseconds / _durationMs;
        _current = Easing.Interpolate(_from, _to, t);
        if (t >= 1)
            _clock.Reset();

        byte alpha = (byte)Math.Round(_current * 255);
        if (alpha != _alpha)
            SetLayeredWindowAttributes(Handle, 0, _alpha = alpha, LWA_ALPHA);
    }

    public void BringToFront() => SetZOrder(HWND_TOPMOST);

    /// <summary>放到指定窗口正下方，让用户正在操作的副屏窗口保持清晰，其余部分仍然变暗。</summary>
    public void PlaceBelow(IntPtr window)
    {
        SetZOrder(HWND_NOTOPMOST);
        SetZOrder(window);
    }

    private void SetZOrder(IntPtr insertAfter) =>
        SetWindowPos(Handle, insertAfter, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);

    protected override void WndProc(ref Message m)
    {
        switch (m.Msg)
        {
            case WM_ERASEBKGND:
                GetClientRect(m.HWnd, out var rect);
                FillRect(m.WParam, ref rect, GetStockObject(BLACK_BRUSH));
                m.Result = 1;
                return;
            case WM_DPICHANGED:
                return; // 尺寸始终等于屏幕物理尺寸，不跟随 DPI 缩放
        }
        base.WndProc(ref m);
    }

    public void Dispose() => DestroyHandle();
}

public static class Easing
{
    /// <summary>ease-out：起步快、收尾慢，拖动滑块时跟手。</summary>
    public static double Interpolate(double from, double to, double t)
    {
        if (t >= 1)
            return to;
        double rest = 1 - Math.Max(t, 0);
        return from + (to - from) * (1 - rest * rest * rest);
    }
}
