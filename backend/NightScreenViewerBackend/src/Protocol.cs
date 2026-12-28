using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NightScreenViewerBackend;

// 前后端协议：stdin / stdout 上每行一条 JSON。
// 前端 -> 后端： {"type":"config","config":{...}}   完整配置，可重复发送
//                {"type":"listApps"}
//                {"type":"notify","title":"...","body":"...","icon":"mirror"}
// 后端 -> 前端： displays / state / apps / error

public enum Effect { None, Mirror, Theater }

/// <summary>某个程序触发时使用的模式；Off 表示遇到它时不要变暗。</summary>
public enum AppMode { Dim, Mirror, Theater, Off }

/// <summary>一个程序的规则：全屏时，以及没有全屏但窗口在最前时，各用什么模式。</summary>
public sealed record AppRule(
    string Exe, AppMode Fullscreen = AppMode.Dim, AppMode Windowed = AppMode.Off);

/// <param name="Opacity">null 表示跟随全局不透明度。</param>
public sealed record DisplaySettings(bool Enabled = true, int? Opacity = null);

public sealed record EngineConfig
{
    public bool Auto { get; init; }
    public bool Manual { get; init; }
    public int Opacity { get; init; } = 50;
    public Effect Effect { get; init; }
    public int AmbientBrightness { get; init; } = 60;

    /// <summary>镜像的模糊强度，0–100。</summary>
    public int MirrorBlur { get; init; } = 50;
    public int FadeMs { get; init; } = 600;

    /// <summary>自动模式下，没有单独设置的程序全屏时也触发。</summary>
    public bool AutoFullscreen { get; init; } = true;
    public IReadOnlyList<AppRule> Apps { get; init; } = [];
    public IReadOnlyDictionary<string, DisplaySettings> Displays { get; init; } =
        new Dictionary<string, DisplaySettings>();

    public DisplaySettings ForDisplay(string id) =>
        Displays.TryGetValue(id, out var settings) ? settings : new DisplaySettings();

    /// <summary>遮罩的不透明度（0–1）。光效模式下遮罩完全不透明：相邻屏幕显示光效，其余屏幕是纯黑。</summary>
    public double OverlayOpacity(string id, Effect effect)
    {
        var settings = ForDisplay(id);
        return !settings.Enabled ? 0
            : effect != Effect.None ? 1
            : Math.Clamp(settings.Opacity ?? Opacity, 0, 100) / 100.0;
    }
}

public sealed record Command(
    string Type, EngineConfig? Config = null,
    string? Title = null, string? Body = null, ToastIcon Icon = ToastIcon.Off);

public static class Protocol
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public static Command? Parse(string line) => JsonSerializer.Deserialize<Command>(line, Options);

    public static string Serialize(object message) => JsonSerializer.Serialize(message, Options);
}

/// <summary>线程安全地向前端写消息；前端已退出时忽略写入错误。</summary>
public sealed class MessageWriter(Stream stream)
{
    private readonly object _gate = new();

    public void Send(object message)
    {
        var bytes = Encoding.UTF8.GetBytes(Protocol.Serialize(message) + "\n");
        lock (_gate)
        {
            try
            {
                stream.Write(bytes);
                stream.Flush();
            }
            catch (IOException)
            {
                // 管道断开：stdin 也会随之结束，由主循环负责退出
            }
        }
    }

    /// <param name="code">前端据此显示翻译后的说明。</param>
    public void Error(string message, string? code = null) => Send(new { type = "error", code, message });
}
