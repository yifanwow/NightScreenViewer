namespace NightScreenViewerBackend;

/// <summary>自动模式的判断：主屏上的前台窗口是否应该触发调暗。</summary>
public static class AutoRule
{
    public static bool Matches(EngineConfig config, ForegroundWindow? window)
    {
        if (window is null || !window.OnPrimary || window.IsShell)
            return false;

        var rule = config.Apps.FirstOrDefault(
            a => string.Equals(a.Exe, window.Exe, StringComparison.OrdinalIgnoreCase));

        return config.RuleMode switch
        {
            RuleMode.Include => rule is not null && (window.Fullscreen || rule.Trigger == AppTrigger.Focus),
            RuleMode.Exclude => rule is null && window.Fullscreen,
            _ => window.Fullscreen,
        };
    }
}
