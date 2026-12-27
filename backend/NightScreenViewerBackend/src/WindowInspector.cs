using System.Runtime.InteropServices;
using System.Text;
using static NightScreenViewerBackend.NativeMethods;

namespace NightScreenViewerBackend;

/// <param name="Exe">小写的可执行文件名，如 game.exe；取不到时为 null。</param>
public sealed record ForegroundWindow(
    IntPtr Handle, string? Exe, string DeviceName, bool OnPrimary, bool Fullscreen, bool IsShell);

public sealed record RunningApp(string Exe, string Title);

public static class WindowInspector
{
    // 桌面、任务栏、开始菜单、Alt+Tab 等外壳窗口，有些会铺满全屏，不能当作全屏应用
    private static readonly HashSet<string> ShellClasses =
    [
        "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Windows.UI.Core.CoreWindow",
        "XamlExplorerHostIslandWindow", "MultitaskingViewFrame", "ForegroundStaging", "TaskSwitcherWnd",
    ];

    public static ForegroundWindow? GetForeground()
    {
        var hWnd = GetForegroundWindow();
        if (hWnd == IntPtr.Zero)
            return null;

        var info = new MONITORINFOEX { Size = Marshal.SizeOf<MONITORINFOEX>() };
        if (!GetMonitorInfo(MonitorFromWindow(hWnd, MONITOR_DEFAULTTONEAREST), ref info)
            || !GetWindowRect(hWnd, out var rect))
            return null;

        bool isShell = ShellClasses.Contains(GetClass(hWnd));
        bool hasCaption = (GetWindowLong(hWnd, GWL_STYLE) & WS_CAPTION) == WS_CAPTION;
        return new ForegroundWindow(
            hWnd,
            GetExe(hWnd),
            info.DeviceName,
            (info.Flags & 1) != 0,
            !isShell && IsFullscreen(rect.ToRectangle(), info.Monitor.ToRectangle(), hasCaption),
            isShell);
    }

    /// <summary>
    /// 窗口盖满整块屏幕即为全屏。带标题栏的窗口只有尺寸与屏幕完全一致才算，
    /// 否则任务栏自动隐藏时，普通的最大化窗口（四周会超出屏幕几像素）会被误判。
    /// </summary>
    public static bool IsFullscreen(Rectangle window, Rectangle monitor, bool hasCaption) =>
        hasCaption ? window == monitor : window.Contains(monitor);

    /// <summary>当前有可见窗口的应用，供设置界面挑选。</summary>
    public static IReadOnlyList<RunningApp> ListApps()
    {
        var apps = new Dictionary<string, RunningApp>();
        EnumWindows((hWnd, _) =>
        {
            if (!IsWindowVisible(hWnd) || (GetWindowLong(hWnd, GWL_EXSTYLE) & WS_EX_TOOLWINDOW) != 0)
                return true;
            if (DwmGetWindowAttribute(hWnd, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0)
                return true;

            var title = new StringBuilder(256);
            if (GetWindowText(hWnd, title, title.Capacity) == 0 || ShellClasses.Contains(GetClass(hWnd)))
                return true;

            if (GetExe(hWnd) is { } exe)
                apps.TryAdd(exe, new RunningApp(exe, title.ToString()));
            return true;
        }, IntPtr.Zero);
        return apps.Values.OrderBy(a => a.Exe).ToList();
    }

    private static string GetClass(IntPtr hWnd)
    {
        var name = new StringBuilder(256);
        GetClassName(hWnd, name, name.Capacity);
        return name.ToString();
    }

    private static string? GetExe(IntPtr hWnd)
    {
        GetWindowThreadProcessId(hWnd, out uint pid);
        var exe = GetProcessExe(pid);
        if (exe != "applicationframehost.exe")
            return exe;

        // UWP 应用的外框属于 ApplicationFrameHost，真正的进程在子窗口上
        string? inner = null;
        EnumChildWindows(hWnd, (child, _) =>
        {
            GetWindowThreadProcessId(child, out uint childPid);
            if (childPid == pid)
                return true;
            inner = GetProcessExe(childPid);
            return inner is null;
        }, IntPtr.Zero);
        return inner ?? exe;
    }

    private static string? GetProcessExe(uint pid)
    {
        // LIMITED 权限对管理员权限运行的游戏也有效
        var process = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (process == IntPtr.Zero)
            return null;
        try
        {
            var path = new StringBuilder(1024);
            int size = path.Capacity;
            return QueryFullProcessImageName(process, 0, path, ref size)
                ? Path.GetFileName(path.ToString()).ToLowerInvariant()
                : null;
        }
        finally
        {
            CloseHandle(process);
        }
    }
}
