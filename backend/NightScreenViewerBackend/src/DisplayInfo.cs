using static NightScreenViewerBackend.NativeMethods;

namespace NightScreenViewerBackend;

/// <param name="Id">显示器设备路径，重启和重新排列后保持不变，用来保存每块屏的设置。</param>
/// <param name="DeviceName">GDI 名称，如 \\.\DISPLAY2，可能会变。</param>
public sealed record DisplayInfo(string Id, string DeviceName, string Name, bool Primary, Rectangle Bounds)
{
    public static IReadOnlyList<DisplayInfo> GetAll()
    {
        var names = QueryNames();
        return Screen.AllScreens
            .Select(s =>
            {
                names.TryGetValue(s.DeviceName, out var known);
                return new DisplayInfo(
                    string.IsNullOrEmpty(known.Path) ? s.DeviceName : known.Path,
                    s.DeviceName,
                    string.IsNullOrEmpty(known.Name) ? s.DeviceName.TrimStart('\\', '.') : known.Name,
                    s.Primary,
                    s.Bounds);
            })
            .OrderBy(d => d.Bounds.X)
            .ThenBy(d => d.Bounds.Y)
            .ToList();
    }

    private static Dictionary<string, (string Name, string Path)> QueryNames()
    {
        var result = new Dictionary<string, (string, string)>();
        if (GetDisplayConfigBufferSizes(QDC_ONLY_ACTIVE_PATHS, out int pathCount, out int modeCount) != 0)
            return result;

        var paths = new DISPLAYCONFIG_PATH_INFO[pathCount];
        var modes = new DISPLAYCONFIG_MODE_INFO[modeCount];
        if (QueryDisplayConfig(QDC_ONLY_ACTIVE_PATHS, ref pathCount, paths, ref modeCount, modes, IntPtr.Zero) != 0)
            return result;

        foreach (var path in paths.Take(pathCount))
        {
            var source = new DISPLAYCONFIG_SOURCE_DEVICE_NAME();
            source.Header.Type = DISPLAYCONFIG_GET_SOURCE_NAME;
            source.Header.Size = System.Runtime.InteropServices.Marshal.SizeOf(source);
            source.Header.Adapter = path.SourceAdapter;
            source.Header.Id = path.SourceId;

            var target = new DISPLAYCONFIG_TARGET_DEVICE_NAME();
            target.Header.Type = DISPLAYCONFIG_GET_TARGET_NAME;
            target.Header.Size = System.Runtime.InteropServices.Marshal.SizeOf(target);
            target.Header.Adapter = path.TargetAdapter;
            target.Header.Id = path.TargetId;

            // 复制模式下同一个 source 对应多个 target，保留第一个即可
            if (DisplayConfigGetDeviceInfo(ref source) == 0 && DisplayConfigGetDeviceInfo(ref target) == 0)
                result.TryAdd(source.GdiDeviceName, (target.FriendlyName, target.DevicePath));
        }
        return result;
    }
}

public enum Side { Left, Right }

public static class DisplayLayout
{
    /// <summary>主屏左右两侧最近的屏幕，镜像 / 剧场效果只用在它们上面。</summary>
    public static IReadOnlyDictionary<string, Side> FindNeighbours(IReadOnlyList<DisplayInfo> displays)
    {
        var result = new Dictionary<string, Side>();
        if (displays.FirstOrDefault(d => d.Primary) is not { } main)
            return result;

        var beside = displays.Where(d =>
            !d.Primary && d.Bounds.Top < main.Bounds.Bottom && d.Bounds.Bottom > main.Bounds.Top).ToList();

        if (beside.Where(d => d.Bounds.Right <= main.Bounds.Left).MaxBy(d => d.Bounds.Right) is { } left)
            result[left.Id] = Side.Left;
        if (beside.Where(d => d.Bounds.Left >= main.Bounds.Right).MinBy(d => d.Bounds.Left) is { } right)
            result[right.Id] = Side.Right;
        return result;
    }
}
