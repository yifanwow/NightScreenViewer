using Microsoft.Win32;
using static NightScreenViewerBackend.NativeMethods;
using Timer = System.Windows.Forms.Timer;

namespace NightScreenViewerBackend;

/// <summary>
/// 核心逻辑：根据配置和前台窗口决定遮罩的显示、透明度和层级。
/// 所有方法只在 UI 线程调用，因此不需要加锁。
/// </summary>
internal sealed class DimmingEngine : IDisposable
{
    private const int PollMs = 400;
    private const int AdjustFadeMs = 150;
    private const int PrepareMs = 120;
    private const int ExitTicks = 2; // 连续两次不满足才退出，避免弹窗、切换窗口时闪烁

    private readonly MessageWriter _output;
    private readonly Timer _poll = new() { Interval = PollMs };
    private readonly Timer _animation = new() { Interval = 15 };
    private readonly Timer _prepare = new() { Interval = PrepareMs };
    private readonly WinEventProc _onWinEvent; // 必须持有引用，否则会被 GC 回收
    private readonly IntPtr[] _hooks;
    private readonly AmbientSession _ambient;

    private readonly Dictionary<string, OverlayWindow> _overlays = [];
    private readonly List<OverlayWindow> _retiring = []; // 正在淡出、即将销毁
    private readonly Dictionary<string, OverlayWindow> _spares = []; // 提前创建好的隐藏窗口，开启时直接使用
    private IReadOnlyList<DisplayInfo> _displays;
    private IReadOnlyDictionary<string, Side> _neighbours;

    private EngineConfig _config = new();
    private readonly ToastWindow _toast = new();
    private Effect? _autoEffect; // 自动模式当前触发的效果，null 表示未触发
    private Effect _effect;
    private int _misses;
    private bool _active;
    private string? _app;
    private (IntPtr Window, string? Device) _lastFocus;

    public DimmingEngine(MessageWriter output)
    {
        _output = output;
        _ambient = new AmbientSession(output);
        _displays = DisplayInfo.GetAll();
        _neighbours = DisplayLayout.FindNeighbours(_displays);

        _poll.Tick += (_, _) => Evaluate(isTick: true);
        _animation.Tick += (_, _) => Animate();
        _prepare.Tick += (_, _) => PrepareNext();
        _prepare.Start();

        _onWinEvent = (_, _, _, _, _, _, _) => Evaluate(isTick: false);
        _hooks = new[] { EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_MOVESIZEEND }
            .Select(e => SetWinEventHook(
                e, e, IntPtr.Zero, _onWinEvent, 0, 0, WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS))
            .ToArray();
        SystemEvents.DisplaySettingsChanged += OnDisplaysChanged;

        SendDisplays();
        SendState();
    }

    public void Handle(Command command)
    {
        switch (command.Type)
        {
            case "config" when command.Config is { } config:
                if (!config.Auto)
                    _autoEffect = null;
                _config = config;
                Evaluate(isTick: false);
                SyncOverlays(AdjustFadeMs);
                break;
            case "notify" when command.Title is { } title:
                if (_displays.FirstOrDefault(d => d.Primary) is { } primary)
                    _toast.Show(title, command.Body ?? "", command.Icon, primary.Bounds);
                break;
            case "listApps":
                _output.Send(new { type = "apps", apps = WindowInspector.ListApps() });
                break;
            default:
                _output.Error($"Unknown command: {command.Type}");
                break;
        }
    }

    private void Evaluate(bool isTick)
    {
        var foreground = _config.Auto || _config.Manual || _overlays.Count > 0
            ? WindowInspector.GetForeground()
            : null;

        if (_config.Auto)
        {
            if (AutoRule.Match(_config, foreground) is { } matched)
            {
                _misses = 0;
                _autoEffect = matched;
                _app = foreground!.Exe;
            }
            else if (_autoEffect is not null && isTick && ++_misses >= ExitTicks)
            {
                _autoEffect = null;
            }
        }

        bool active = _config.Auto ? _autoEffect is not null : _config.Manual;
        // 淡出时保持原来的效果
        var effect = !active ? _effect : _autoEffect ?? _config.Effect;
        if (active != _active || effect != _effect)
        {
            _active = active;
            _effect = effect;
            _misses = 0;
            SyncOverlays(_config.FadeMs);
            SendState();
        }
        // 空闲时完全停掉轮询
        _poll.Enabled = _config.Auto || _active;
        UpdateZOrder(foreground);
    }

    private void SyncOverlays(int fadeMs)
    {
        foreach (var display in _displays.Where(d => !d.Primary))
        {
            var settings = _config.ForDisplay(display.Id);
            var effect = _neighbours.ContainsKey(display.Id) ? _effect : Effect.None;
            double target = !_active || !settings.Enabled ? 0
                : effect != Effect.None ? 1
                : Math.Clamp(settings.Opacity ?? _config.Opacity, 0, 100) / 100.0;

            _overlays.TryGetValue(display.Id, out var overlay);
            if (overlay is not null && target > 0 && overlay.Effect != effect)
            {
                // 切换效果：旧遮罩淡出的同时新遮罩淡入
                _overlays.Remove(display.Id);
                _retiring.Add(overlay);
                overlay.FadeTo(0, _config.FadeMs);
                overlay = null;
            }
            if (overlay is null && target > 0)
            {
                if (!_spares.Remove(display.Id, out overlay))
                    overlay = new OverlayWindow(display);
                overlay.Show(effect);
                _overlays[display.Id] = overlay;
                _lastFocus = default;
                fadeMs = _config.FadeMs;
            }
            overlay?.FadeTo(target, fadeMs);
        }
        UpdateAmbient();
        Animate();
        _prepare.Start();
    }

    /// <summary>
    /// 补齐备用窗口，每次只建一个，避免长时间占用 UI 线程。
    /// 动画进行中，或自动模式已触发（可能正在玩游戏）时先不建，以免造成掉帧。
    /// </summary>
    private void PrepareNext()
    {
        if (_animation.Enabled || (_config.Auto && _active))
            return;
        if (_toast.Prepare())
            return;
        var missing = _displays.FirstOrDefault(d =>
            !d.Primary && _config.ForDisplay(d.Id).Enabled && !_spares.ContainsKey(d.Id));
        if (missing is null)
            _prepare.Stop();
        else
            _spares[missing.Id] = new OverlayWindow(missing);
    }

    private void Animate()
    {
        foreach (var overlay in _overlays.Values.Concat(_retiring))
            overlay.Step();

        var gone = _overlays.Values.Concat(_retiring).Where(o => o.IsGone).ToList();
        if (gone.Count > 0)
        {
            foreach (var overlay in gone)
            {
                if (!_retiring.Remove(overlay))
                    _overlays.Remove(overlay.Display.Id);
            }
            UpdateAmbient(); // 先停止向窗口渲染，再销毁窗口
            gone.ForEach(o => o.Dispose());
        }
        _animation.Enabled = _overlays.Values.Concat(_retiring).Any(o => o.IsFading);
    }

    private void UpdateAmbient()
    {
        var targets = _overlays.Values.Concat(_retiring)
            .Where(o => o.Effect != Effect.None && _neighbours.ContainsKey(o.Display.Id))
            .Select(o => new AmbientTarget(o.Handle, _neighbours[o.Display.Id], o.Effect))
            .ToArray();
        var primary = _displays.FirstOrDefault(d => d.Primary);
        _ambient.Update(primary?.DeviceName, targets, new AmbientLook(
            Math.Clamp(_config.AmbientBrightness, 0, 100) / 100f, _config.MirrorBlur, _config.FadeMs));
    }

    /// <summary>
    /// 用户在副屏上操作某个窗口时，把那块屏的遮罩放到该窗口下面；焦点离开后恢复到最前。
    /// </summary>
    private void UpdateZOrder(ForegroundWindow? foreground)
    {
        if (_overlays.Count == 0 || foreground is null)
            return;
        // 对话框以它的主窗口为准，否则主窗口会被遮住
        var owner = GetAncestor(foreground.Handle, GA_ROOTOWNER);
        var focus = (owner == IntPtr.Zero ? foreground.Handle : owner, foreground.DeviceName);
        if (focus == _lastFocus)
            return;
        _lastFocus = focus;

        foreach (var overlay in _overlays.Values)
        {
            if (!foreground.IsShell && overlay.Display.DeviceName == foreground.DeviceName)
                overlay.PlaceBelow(focus.Item1);
            else
                overlay.BringToFront();
        }
    }

    private void OnDisplaysChanged(object? sender, EventArgs e)
    {
        _displays = DisplayInfo.GetAll();
        _neighbours = DisplayLayout.FindNeighbours(_displays);

        var old = _overlays.Values.Concat(_retiring).Concat(_spares.Values).ToList();
        _overlays.Clear();
        _retiring.Clear();
        _spares.Clear();
        UpdateAmbient();
        old.ForEach(o => o.Dispose());

        SendDisplays();
        SyncOverlays(_config.FadeMs);
        Evaluate(isTick: false);
    }

    private void SendDisplays() => _output.Send(new
    {
        type = "displays",
        displays = _displays.Select(d => new
        {
            d.Id, d.Name, d.Primary,
            d.Bounds.X, d.Bounds.Y, d.Bounds.Width, d.Bounds.Height,
            ambient = _neighbours.ContainsKey(d.Id),
        }),
    });

    private void SendState() => _output.Send(new
    {
        type = "state",
        active = _active,
        effect = _effect,
        app = _active && _config.Auto ? _app : null,
    });

    public void Dispose()
    {
        SystemEvents.DisplaySettingsChanged -= OnDisplaysChanged;
        foreach (var hook in _hooks)
            UnhookWinEvent(hook);
        _poll.Dispose();
        _animation.Dispose();
        _prepare.Dispose();
        _ambient.Update(null, [], new AmbientLook(0, 0, 0));
        _toast.Dispose();
        foreach (var overlay in _overlays.Values.Concat(_retiring).Concat(_spares.Values))
            overlay.Dispose();
    }
}
