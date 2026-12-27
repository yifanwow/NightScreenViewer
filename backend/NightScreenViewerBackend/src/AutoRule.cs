namespace NightScreenViewerBackend;

/// <summary>自动模式的判断：主屏上的前台窗口应该触发哪种效果，null 表示不触发。</summary>
public static class AutoRule
{
    public static Effect? Match(EngineConfig config, ForegroundWindow? window)
    {
        if (window is null || !window.OnPrimary || window.IsShell)
            return null;

        var rule = config.Apps.FirstOrDefault(
            a => string.Equals(a.Exe, window.Exe, StringComparison.OrdinalIgnoreCase));

        // 单独设置过的程序只按自己的规则走
        if (rule is not null)
        {
            bool triggered = window.Fullscreen || rule.Trigger == AppTrigger.Focus;
            return triggered ? rule.Mode switch
            {
                AppMode.Dim => Effect.None,
                AppMode.Mirror => Effect.Mirror,
                AppMode.Theater => Effect.Theater,
                _ => null,
            } : null;
        }
        return config.AutoFullscreen && window.Fullscreen ? config.Effect : null;
    }
}
