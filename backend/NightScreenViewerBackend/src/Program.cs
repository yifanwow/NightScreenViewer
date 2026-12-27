using System.Text;
using System.Text.Json;

namespace NightScreenViewerBackend;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        // 必须在创建任何窗口之前设置，否则混合缩放的多屏环境会拿到错误的屏幕尺寸
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);

        var ui = new WindowsFormsSynchronizationContext();
        SynchronizationContext.SetSynchronizationContext(ui);

        var output = new MessageWriter(Console.OpenStandardOutput());
        Application.ThreadException += (_, e) => output.Error(e.Exception.Message);

        using var engine = new DimmingEngine(output);
        new Thread(() => ReadCommands(ui, engine, output)) { IsBackground = true, Name = "stdin" }.Start();

        Application.Run();
    }

    private static void ReadCommands(SynchronizationContext ui, DimmingEngine engine, MessageWriter output)
    {
        using var reader = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false));
        while (reader.ReadLine() is { } line)
        {
            if (line.Length == 0)
                continue;
            try
            {
                if (Protocol.Parse(line) is { } command)
                    ui.Post(_ => engine.Handle(command), null);
            }
            catch (JsonException ex)
            {
                output.Error($"Invalid command: {ex.Message}");
            }
        }

        // stdin 结束 = 前端已退出（包括崩溃），后端随之退出，遮罩不会残留
        ui.Post(_ => Application.ExitThread(), null);
    }
}
