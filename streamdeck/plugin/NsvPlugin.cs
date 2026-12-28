// Stream Deck 插件：旋钮调整遮罩深浅或光效亮度，三个按钮开关 遮罩 / 镜像 / 剧场。
// 通过命名管道和 NightScreenViewer 通信（协议见 code/remote.js），状态由它主动推送，不轮询。
// 它没在运行时，按下按钮会在后台启动它，再执行这次操作。
// 只用 Windows 自带的 C# 5 编译器编译，不需要安装 SDK（见 streamdeck/build.ps1）。
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.IO.Pipes;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

static class NsvPlugin
{
    const string Prefix = "com.yifanovo.nightscreenviewer.";
    const string DialAction = Prefix + "dial";
    const string GlowAction = Prefix + "glow"; // 短按剧场，长按镜像
    const int LongPressMs = 500;
    const int StepPerTick = 2; // 旋钮每转一格改变的百分比

    static readonly JavaScriptSerializer Json = new JavaScriptSerializer();
    static readonly ClientWebSocket Socket = new ClientWebSocket();
    static readonly object Gate = new object(); // 保护 Keys、mode、opacity 和发送
    static readonly Dictionary<string, string> Keys = new Dictionary<string, string>(); // context -> action
    static readonly Nsv App = new Nsv(OnState, OnFailed);
    static string mode; // dim / mirror / theater，null = 都没开
    static int opacity;
    static int? brightness; // 镜像 / 剧场的光效亮度，1.4.0 的 NSV 不提供
    static readonly Dictionary<string, Timer> Presses = new Dictionary<string, Timer>(); // 按着、还没到长按时间的合并按钮
    static volatile string lastUsed; // 最近操作的按键，启动失败时在它上面显示警告

    static int Main(string[] args)
    {
        var opt = new Dictionary<string, string>();
        for (int i = 0; i + 1 < args.Length; i += 2) opt[args[i]] = args[i + 1];
        if (!opt.ContainsKey("-port") || !opt.ContainsKey("-pluginUUID") || !opt.ContainsKey("-registerEvent"))
            return 1;

        try
        {
            Socket.ConnectAsync(new Uri("ws://127.0.0.1:" + opt["-port"]), CancellationToken.None).Wait();
            Send(Message(opt["-registerEvent"], "uuid", opt["-pluginUUID"]));
            App.Start();
            string text;
            while ((text = Receive()) != null) Handle(text);
        }
        catch (AggregateException) { } // 连接断开：正常退出
        return 0;
    }

    static void Handle(string text)
    {
        var msg = Json.Deserialize<Dictionary<string, object>>(text);
        object ev, ctx, act, data;
        if (!msg.TryGetValue("event", out ev) || !msg.TryGetValue("context", out ctx) || !msg.TryGetValue("action", out act)) return;
        string context = (string)ctx, action = (string)act;
        var payload = msg.TryGetValue("payload", out data) ? data as Dictionary<string, object> : null;

        switch ((string)ev)
        {
            case "willAppear":
                lock (Gate) { Keys[context] = action; Show(context); }
                App.Wake();
                break;
            case "willDisappear":
                lock (Gate) Keys.Remove(context);
                EndPress(context);
                break;
            case "keyDown":
                lastUsed = context;
                if (action == GlowAction) BeginPress(context);
                else App.Command(Message("toggle", "mode", action.Substring(Prefix.Length)));
                break;
            case "keyUp":
                if (action == GlowAction && EndPress(context)) App.Command(Message("toggle", "mode", "theater"));
                break;
            case "dialDown":
                lastUsed = context;
                App.Command(Message("toggle", "mode", "dim"));
                break;
            case "dialRotate":
                // 按着时的转动多半是按下带出来的误触
                if (payload == null || true.Equals(payload["pressed"])) break;
                lastUsed = context;
                int delta = Convert.ToInt32(payload["ticks"]) * StepPerTick;
                // 没开遮罩时往回转没有意义，不为它启动程序
                if (delta > 0 || App.Connected) App.Command(Message("adjust", "delta", delta));
                break;
        }
    }

    // 到了长按时间立刻切换镜像，不等松手
    static void BeginPress(string context)
    {
        EndPress(context);
        lock (Presses)
            Presses[context] = new Timer(delegate
            {
                if (EndPress(context)) App.Command(Message("toggle", "mode", "mirror"));
            }, null, LongPressMs, Timeout.Infinite);
    }

    // 松手和到时间谁先到谁生效：只有第一个返回 true
    static bool EndPress(string context)
    {
        lock (Presses)
        {
            Timer timer;
            if (!Presses.TryGetValue(context, out timer)) return false;
            timer.Dispose();
            return Presses.Remove(context);
        }
    }

    static void OnState(string newMode, int newOpacity, int? newBrightness)
    {
        lock (Gate)
        {
            mode = newMode;
            opacity = newOpacity;
            brightness = newBrightness;
            foreach (string context in Keys.Keys) Show(context);
        }
    }

    static void OnFailed()
    {
        SendTo(lastUsed, "showAlert", null);
    }

    static void Show(string context)
    {
        string action = Keys[context];
        if (action == GlowAction)
        {
            string image = mode == "theater" || mode == "mirror" ? mode : "off";
            SendTo(context, "setImage", new Dictionary<string, object> {
                { "image", TouchStrip.DataUri(File.ReadAllBytes(Path.Combine(TouchStrip.Images, "glow-" + image + "@2x.png"))) } });
            return;
        }
        if (action != DialAction)
        {
            bool on = action == Prefix + mode;
            SendTo(context, "setState", new Dictionary<string, object> { { "state", on ? 1 : 0 } });
            return;
        }
        string name = mode == "mirror" ? "镜像" : mode == "theater" ? "剧场" : "遮罩";
        int? level = mode == null ? 0 : mode == "dim" ? opacity : brightness;
        string value = mode == null ? "关" : level == null ? "开" : level + "%";
        SendTo(context, "setFeedback", new Dictionary<string, object> {
            { "canvas", TouchStrip.Draw(mode ?? "dim", mode != null, name, value, level ?? 0) } });
    }

    static Dictionary<string, object> Message(string name, string key, object value)
    {
        // Stream Deck 的消息用 event，NSV 的用 type
        return new Dictionary<string, object> { { key == "uuid" ? "event" : "type", name }, { key, value } };
    }

    static void SendTo(string context, string ev, object payload)
    {
        var message = new Dictionary<string, object> { { "event", ev }, { "context", context } };
        if (payload != null) message["payload"] = payload;
        try { Send(message); }
        catch (AggregateException) { } // Stream Deck 已断开，主线程会退出
        catch (InvalidOperationException) { }
    }

    static void Send(object message)
    {
        byte[] data = Encoding.UTF8.GetBytes(Json.Serialize(message));
        lock (Gate)
            Socket.SendAsync(new ArraySegment<byte>(data), WebSocketMessageType.Text, true, CancellationToken.None).Wait();
    }

    static string Receive()
    {
        var buffer = new byte[8192];
        using (var ms = new MemoryStream())
        {
            while (true)
            {
                var r = Socket.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None).Result;
                if (r.MessageType == WebSocketMessageType.Close) return null;
                ms.Write(buffer, 0, r.Count);
                if (r.EndOfMessage) return Encoding.UTF8.GetString(ms.ToArray());
            }
        }
    }
}

// 触摸条上旋钮对应的一格（200 x 100）。内置布局的文字不能选字体，所以整格自己画成图片。
static class TouchStrip
{
    public static readonly string Images = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "images");
    static readonly Font NameFont = new Font("Microsoft YaHei UI", 17, FontStyle.Regular, GraphicsUnit.Pixel);
    static readonly Font ValueFont = new Font("Microsoft YaHei UI", 30, FontStyle.Bold, GraphicsUnit.Pixel);
    static readonly Color White = Color.FromArgb(255, 254, 249);

    public static string Draw(string icon, bool on, string name, string value, int percent)
    {
        using (var bitmap = new Bitmap(200, 100))
        using (var g = Graphics.FromImage(bitmap))
        using (var bright = new SolidBrush(Color.FromArgb(on ? 255 : 120, White)))
        using (var soft = new SolidBrush(Color.FromArgb(on ? 170 : 110, White)))
        using (var right = new StringFormat { Alignment = StringAlignment.Far })
        using (var image = Image.FromFile(Path.Combine(Images, icon + (on ? "-on" : "-off") + "@2x.png")))
        using (var stream = new MemoryStream())
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.DrawImage(image, 4, 8, 76, 76);
            g.DrawString(name, NameFont, soft, new RectangleF(80, 9, 108, 26), right);
            g.DrawString(value, ValueFont, bright, new RectangleF(80, 31, 110, 42), right);
            Bar(g, 100, Color.FromArgb(50, White));
            if (percent > 0) Bar(g, percent, White);
            bitmap.Save(stream, ImageFormat.Png);
            return DataUri(stream.ToArray());
        }
    }

    public static string DataUri(byte[] png) { return "data:image/png;base64," + Convert.ToBase64String(png); }

    static void Bar(Graphics g, int percent, Color color)
    {
        using (var pen = new Pen(color, 5) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawLine(pen, 88, 84, 88 + 97f * percent / 100, 84);
    }
}

// 和 NightScreenViewer 的连接。后台线程平时要么在等它发来状态，要么在睡眠；
// 它启动时会改写 control.json，由文件通知叫醒，所以先开后开都能连上。
class Nsv
{
    const string PipeName = "NightScreenViewer";
    const int LaunchTimeoutMs = 20000;
    static readonly string Folder = Path.Combine(Environment.GetEnvironmentVariable("APPDATA") ?? "", "nightscreenviewer");
    static readonly string ControlFile = Path.Combine(Folder, "control.json");

    readonly Action<string, int, int?> onState;
    readonly Action onFailed;
    readonly JavaScriptSerializer json = new JavaScriptSerializer();
    readonly AutoResetEvent wake = new AutoResetEvent(false);
    readonly object gate = new object(); // 保护 pipe 和 pending
    readonly List<string> pending = new List<string>(); // 等连上以后再发
    NamedPipeClientStream pipe;
    FileSystemWatcher watcher;

    public Nsv(Action<string, int, int?> onState, Action onFailed) { this.onState = onState; this.onFailed = onFailed; }

    public bool Connected { get { lock (gate) return pipe != null; } }

    public void Start()
    {
        var thread = new Thread(Run);
        thread.IsBackground = true;
        thread.Start();
    }

    public void Wake() { wake.Set(); }

    public void Command(object command)
    {
        string line = json.Serialize(command) + "\n";
        lock (gate)
        {
            if (pipe != null) Write(line);
            else pending.Add(line);
        }
        wake.Set();
    }

    void Run()
    {
        while (true)
        {
            wake.WaitOne();
            Watch();
            if (!Connect() && !(HasPending() && LaunchAndConnect()))
            {
                if (HasPending()) { lock (gate) pending.Clear(); onFailed(); }
                continue;
            }
            ReadStates();
            onState(null, 0, null);
        }
    }

    bool HasPending() { lock (gate) return pending.Count > 0; }

    bool Connect()
    {
        var client = new NamedPipeClientStream(".", PipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        try { client.Connect(0); }
        catch (Exception e)
        {
            client.Dispose();
            if (e is TimeoutException || e is IOException || e is UnauthorizedAccessException) return false;
            throw;
        }
        lock (gate)
        {
            pipe = client;
            foreach (string line in pending) Write(line);
            pending.Clear();
        }
        return true;
    }

    bool LaunchAndConnect()
    {
        try
        {
            var info = json.Deserialize<Dictionary<string, object>>(File.ReadAllText(ControlFile));
            string exe = (string)info["exe"];
            // 不指定工作目录的话它会占用插件的文件夹，Stream Deck 就无法更新插件
            using (Process.Start(new ProcessStartInfo(exe, "--hidden") { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(exe) })) { }
        }
        catch (Exception) { return false; } // 没安装过、已经移走，或文件损坏：按钮上显示警告
        for (var clock = Stopwatch.StartNew(); clock.ElapsedMilliseconds < LaunchTimeoutMs; Thread.Sleep(150))
            if (Connect()) return true;
        return false;
    }

    void ReadStates()
    {
        try
        {
            using (var reader = new StreamReader(pipe, Encoding.UTF8))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    var state = json.Deserialize<Dictionary<string, object>>(line);
                    if (!"state".Equals(state["type"])) continue;
                    object glow;
                    state.TryGetValue("brightness", out glow);
                    onState((string)state["mode"], Convert.ToInt32(state["opacity"]), glow as int?);
                }
            }
        }
        catch (IOException) { }
        catch (ObjectDisposedException) { }
        lock (gate) pipe = null;
    }

    // 只在持有 gate 时调用
    void Write(string line)
    {
        byte[] data = Encoding.UTF8.GetBytes(line);
        try { pipe.Write(data, 0, data.Length); }
        catch (IOException) { } // 它刚刚退出，读取线程会处理
        catch (ObjectDisposedException) { }
    }

    void Watch()
    {
        if (watcher != null || !Directory.Exists(Folder)) return;
        watcher = new FileSystemWatcher(Folder, Path.GetFileName(ControlFile));
        FileSystemEventHandler handler = delegate { wake.Set(); };
        watcher.Changed += handler;
        watcher.Created += handler;
        watcher.EnableRaisingEvents = true;
    }
}
