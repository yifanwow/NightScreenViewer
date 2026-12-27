using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using static NightScreenViewerBackend.NativeMethods;
using Timer = System.Windows.Forms.Timer;

namespace NightScreenViewerBackend;

public enum ToastIcon { Off, Dim, Mirror, Theater }

/// <summary>
/// 主屏右上角的通知。用分层窗口直接绘制：不抢焦点、点击穿透，消失后只隐藏窗口，下次可以立即显示。
/// </summary>
internal sealed class ToastWindow : NativeWindow, IDisposable
{
    private const int Width = 300, Height = 72, Margin = 24, Slide = 24; // 96 DPI 下的尺寸
    private const int FadeInMs = 260, StayMs = 2200, FadeOutMs = 320;

    private readonly Timer _timer = new() { Interval = 15 };
    private readonly Stopwatch _clock = new();
    private Bitmap? _image;
    private Point _position;
    private int _slide;
    private double _offsetMs; // 动画从哪一刻开始播放

    public ToastWindow() => _timer.Tick += (_, _) => Animate();

    /// <summary>提前创建隐藏的窗口（创建较慢）；已经有了则返回 false。</summary>
    public bool Prepare()
    {
        if (Handle != IntPtr.Zero)
            return false;
        CreateHandle(new CreateParams
        {
            Caption = "NightScreenViewer Toast",
            Style = WS_POPUP,
            ExStyle = WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TOPMOST,
        });
        return true;
    }

    public void Show(string title, string body, ToastIcon icon, Rectangle primary)
    {
        // 连续触发时直接换内容，不重新播放进入动画
        Prepare();
        bool visible = _timer.Enabled;
        double shown = visible ? Math.Min(_clock.Elapsed.TotalMilliseconds, FadeInMs) : 0;
        if (_clock.Elapsed.TotalMilliseconds > FadeInMs + StayMs)
            shown = FadeInMs; // 正在淡出，恢复为完全显示
        if (!visible) // 先移到主屏，才能得到主屏的缩放比例
            SetWindowPos(Handle, IntPtr.Zero, primary.X, primary.Y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);

        float scale = GetDpiForWindow(Handle) / 96f;
        _slide = (int)(Slide * scale);
        _position = new Point(
            primary.Right - (int)((Width + Margin) * scale), primary.Top + (int)(Margin * scale));
        _image?.Dispose();
        _image = Draw(title, body, icon, scale);

        _offsetMs = shown;
        _clock.Restart();
        _timer.Start();
        Animate();
        SetWindowPos(Handle, HWND_TOPMOST, 0, 0, 0, 0,
            SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);
    }

    private void Animate()
    {
        double elapsed = _clock.Elapsed.TotalMilliseconds + _offsetMs;
        double leaving = elapsed - FadeInMs - StayMs;
        if (leaving >= FadeOutMs)
        {
            Hide();
            return;
        }
        double visible = leaving > 0
            ? Easing.Interpolate(1, 0, leaving / FadeOutMs)
            : Easing.Interpolate(0, 1, elapsed / FadeInMs);
        Render((byte)Math.Round(visible * 255), (int)Math.Round((1 - visible) * _slide));
        // 停留期间画面不变，不需要按帧刷新
        _timer.Interval = elapsed >= FadeInMs && leaving <= 0 ? Math.Max(15, (int)-leaving) : 15;
    }

    private void Render(byte alpha, int offset)
    {
        var screen = GetDC(IntPtr.Zero);
        var memory = CreateCompatibleDC(screen);
        var bitmap = _image!.GetHbitmap(Color.FromArgb(0));
        var previous = SelectObject(memory, bitmap);
        try
        {
            var position = new Point(_position.X + offset, _position.Y);
            var size = _image.Size;
            var source = Point.Empty;
            var blend = new BLENDFUNCTION { SourceConstantAlpha = alpha, AlphaFormat = 1 };
            UpdateLayeredWindow(Handle, screen, ref position, ref size, memory, ref source, 0, ref blend, 2);
        }
        finally
        {
            SelectObject(memory, previous);
            DeleteObject(bitmap);
            DeleteDC(memory);
            ReleaseDC(IntPtr.Zero, screen);
        }
    }

    private static Bitmap Draw(string title, string body, ToastIcon icon, float scale)
    {
        var bitmap = new Bitmap((int)(Width * scale), (int)(Height * scale), PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(bitmap);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.ScaleTransform(scale, scale);

        using (var card = RoundedRectangle(new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), 16))
        using (var fill = new SolidBrush(Color.FromArgb(242, 23, 20, 33)))
        using (var border = new Pen(Color.FromArgb(70, 190, 150, 230)))
        {
            g.FillPath(fill, card);
            g.DrawPath(border, card);
        }
        DrawIcon(g, icon, 18, 24);

        using var titleFont = new Font("Microsoft YaHei UI", 16, FontStyle.Regular, GraphicsUnit.Pixel);
        using var bodyFont = new Font("Microsoft YaHei UI", 13, FontStyle.Regular, GraphicsUnit.Pixel);
        using var titleBrush = new SolidBrush(Color.FromArgb(244, 240, 250));
        using var bodyBrush = new SolidBrush(Color.FromArgb(172, 164, 190));
        using var format = new StringFormat(StringFormatFlags.NoWrap)
        {
            Trimming = StringTrimming.EllipsisCharacter,
            LineAlignment = StringAlignment.Center,
        };
        const float left = 92, width = Width - left - 16;
        if (body.Length == 0)
        {
            g.DrawString(title, titleFont, titleBrush, new RectangleF(left, 0, width, Height), format);
        }
        else
        {
            g.DrawString(title, titleFont, titleBrush, new RectangleF(left, 14, width, 22), format);
            g.DrawString(body, bodyFont, bodyBrush, new RectangleF(left, 37, width, 20), format);
        }
        return bitmap;
    }

    /// <summary>三块小屏幕，两侧按当前模式着色，与主界面的模式图示一致。</summary>
    private static void DrawIcon(Graphics g, ToastIcon icon, float x, float y)
    {
        var bright = Color.FromArgb(201, 140, 240);
        var dark = Color.FromArgb(52, 45, 70);
        var left = new RectangleF(x, y + 4, 16, 16);
        var right = new RectangleF(x + 44, y + 4, 16, 16);

        using (var main = new SolidBrush(bright))
        using (var path = RoundedRectangle(new RectangleF(x + 19, y, 22, 24), 3))
            g.FillPath(main, path);

        foreach (var (side, isLeft) in new[] { (left, true), (right, false) })
        {
            var near = icon switch
            {
                ToastIcon.Off => bright,
                ToastIcon.Dim => dark,
                _ => Color.FromArgb(icon == ToastIcon.Mirror ? 200 : 140, bright),
            };
            var far = icon == ToastIcon.Off ? bright : dark;
            var area = RectangleF.Inflate(side, 1, 1);
            using var brush = new LinearGradientBrush(
                area, isLeft ? far : near, isLeft ? near : far, LinearGradientMode.Horizontal);
            using var path = RoundedRectangle(side, 3);
            g.FillPath(brush, path);
        }
    }

    private static GraphicsPath RoundedRectangle(RectangleF r, float radius)
    {
        float d = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    private void Hide()
    {
        _timer.Stop();
        _clock.Reset();
        _image?.Dispose();
        _image = null;
        if (Handle != IntPtr.Zero)
            SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0,
                SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_HIDEWINDOW);
    }

    public void Dispose()
    {
        Hide();
        if (Handle != IntPtr.Zero)
            DestroyHandle();
        _timer.Dispose();
    }
}
