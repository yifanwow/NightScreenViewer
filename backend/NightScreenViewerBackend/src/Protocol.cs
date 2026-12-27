using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NightScreenViewerBackend;

// 前后端协议：stdin / stdout 上每行一条 JSON。
// 前端 -> 后端： {"type":"config","config":{...}}   完整配置，可重复发送
//                {"type":"listApps"}
// 后端 -> 前端： displays / state / apps / error

public enum Effect { None, Mirror, Theater }

public enum RuleMode { All, Include, Exclude }

public enum AppTrigger { Fullscreen, Focus }

public sealed record AppRule(string Exe, AppTrigger Trigger = AppTrigger.Fullscreen);

/// <param name="Opacity">null 表示跟随全局不透明度。</param>
public sealed record DisplaySettings(bool Enabled = true, int? Opacity = null);

public sealed record EngineConfig
{
    public bool Auto { get; init; }
    public bool Manual { get; init; }
    public int Opacity { get; init; } = 50;
    public Effect Effect { get; init; }
    public int AmbientBrightness { get; init; } = 60;
    public int FadeMs { get; init; } = 600;
    public RuleMode RuleMode { get; init; }
    public IReadOnlyList<AppRule> Apps { get; init; } = [];
    public IReadOnlyDictionary<string, DisplaySettings> Displays { get; init; } =
        new Dictionary<string, DisplaySettings>();

    public DisplaySettings ForDisplay(string id) =>
        Displays.TryGetValue(id, out var settings) ? settings : new DisplaySettings();
}

public sealed record Command(string Type, EngineConfig? Config = null);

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

    public void Error(string message) => Send(new { type = "error", message });
}
