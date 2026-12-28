using System.Drawing;
using System.Runtime.InteropServices;
using NightScreenViewerBackend;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Xunit;


public class AutoRuleTests
{
    private static ForegroundWindow Window(
        string? exe = "game.exe", bool primary = true, bool fullscreen = true, bool shell = false) =>
        new(1, exe, @"\\.\DISPLAY1", primary, fullscreen, shell);

    private static EngineConfig Config(bool anyFullscreen, params AppRule[] apps) =>
        new() { Auto = true, AutoFullscreen = anyFullscreen, Effect = Effect.Mirror, Apps = apps };

    [Fact]
    public void AnyFullscreenAppOnPrimaryUsesTheGlobalEffect()
    {
        var config = Config(true);
        Assert.Equal(Effect.Mirror, AutoRule.Match(config, Window()));
        Assert.Equal(Effect.Mirror, AutoRule.Match(config, Window(exe: null)));
        Assert.Null(AutoRule.Match(config, Window(fullscreen: false)));
        Assert.Null(AutoRule.Match(config, Window(primary: false)));
        Assert.Null(AutoRule.Match(config, Window(shell: true)));
        Assert.Null(AutoRule.Match(config, null));
        Assert.Null(AutoRule.Match(Config(false), Window()));
    }

    [Fact]
    public void ListedAppsUseTheirOwnModes()
    {
        var config = Config(false,
            new AppRule("Game.exe", AppMode.Theater),
            new AppRule("vlc.exe", AppMode.Theater, AppMode.Dim));
        Assert.Equal(Effect.Theater, AutoRule.Match(config, Window()));
        Assert.Null(AutoRule.Match(config, Window(fullscreen: false)));
        Assert.Null(AutoRule.Match(config, Window(exe: "chrome.exe")));
        Assert.Equal(Effect.None, AutoRule.Match(config, Window(exe: "vlc.exe", fullscreen: false)));
        Assert.Equal(Effect.Theater, AutoRule.Match(config, Window(exe: "vlc.exe")));
        Assert.Null(AutoRule.Match(config, Window(exe: "vlc.exe", primary: false)));
    }

    [Fact]
    public void AppSetToOffNeverTriggers()
    {
        var config = Config(true, new AppRule("game.exe", AppMode.Off));
        Assert.Null(AutoRule.Match(config, Window()));
        Assert.Null(AutoRule.Match(config, Window(fullscreen: false)));
        Assert.Equal(Effect.Mirror, AutoRule.Match(config, Window(exe: "chrome.exe")));
    }
}

public class FullscreenTests
{
    private static readonly Rectangle Monitor = new(0, 0, 2560, 1440);

    [Fact]
    public void BorderlessCoveringMonitorIsFullscreen()
    {
        Assert.True(WindowInspector.IsFullscreen(Monitor, Monitor, hasCaption: false));
        Assert.True(WindowInspector.IsFullscreen(new(-1, -1, 2562, 1442), Monitor, hasCaption: false));
        Assert.False(WindowInspector.IsFullscreen(new(0, 0, 2560, 1400), Monitor, hasCaption: false));
    }

    [Fact]
    public void MaximizedWindowWithHiddenTaskbarIsNotFullscreen() =>
        Assert.False(WindowInspector.IsFullscreen(new(-8, -8, 2576, 1456), Monitor, hasCaption: true));
}

public class DisplayLayoutTests
{
    private static DisplayInfo Display(string id, int x, int y, int w, int h, bool primary = false) =>
        new(id, id, id, primary, new Rectangle(x, y, w, h));

    [Fact]
    public void PicksNearestScreenOnEachSide()
    {
        var sides = DisplayLayout.FindNeighbours(
        [
            Display("left", -1920, 196, 1920, 1080),
            Display("main", 0, 0, 2560, 1440, primary: true),
            Display("right", 2560, 0, 2560, 1440),
            Display("far", 5120, 0, 3840, 1100),
            Display("above", 0, -1440, 2560, 1440),
        ]);
        Assert.Equal(2, sides.Count);
        Assert.Equal(Side.Left, sides["left"]);
        Assert.Equal(Side.Right, sides["right"]);
    }
}

public class AmbientImageTests
{
    [Fact]
    public void MirrorBlurIsAdjustableAndTheaterIsNot()
    {
        Assert.Equal((2, 0f), AmbientImage.BlurPlan(Effect.Mirror, 0, 2560)); // 640 像素宽，不模糊
        Assert.Equal(5, AmbientImage.BlurPlan(Effect.Mirror, 100, 2560).Level);
        Assert.Equal(
            AmbientImage.BlurPlan(Effect.Mirror, 100, 2560), AmbientImage.BlurPlan(Effect.Mirror, 500, 2560));
        Assert.Equal(
            AmbientImage.BlurPlan(Effect.Theater, 0, 2560), AmbientImage.BlurPlan(Effect.Theater, 100, 2560));
    }

    [Theory]
    [InlineData(1366)]
    [InlineData(1920)]
    [InlineData(2560)]
    [InlineData(3440)]
    [InlineData(3840)]
    public void MirrorGetsBlurrierWithEveryStep(int screenWidth)
    {
        double last = -1;
        for (int blur = 0; blur <= 100; blur += 5)
        {
            var (level, pixels) = AmbientImage.BlurPlan(Effect.Mirror, blur, screenWidth);
            Assert.InRange(screenWidth >> level, 1, 640);
            double sigma = pixels * (1 << level);
            Assert.True(sigma > last, $"{blur}%: {sigma} <= {last}");
            last = sigma;
        }
    }

    [Theory]
    [InlineData(0.3f)]
    [InlineData(0.8f)]
    public void StopsOnlyAfterThePictureHasSettled(float smoothing)
    {
        double left = 255 * Math.Pow(1 - smoothing, AmbientImage.FramesToSettle(smoothing));
        Assert.InRange(left, 0, 0.5);
    }
}

/// <summary>在 WARP（系统自带的软件渲染）上运行真正的着色器，不需要显卡。</summary>
public sealed class AmbientRendererTests : IDisposable
{
    private const int W = 20, H = 4;

    private readonly ID3D11Device _device;
    private readonly ID3D11DeviceContext _context;
    private readonly AmbientRenderer _renderer;

    public AmbientRendererTests()
    {
        D3D11.D3D11CreateDevice(null, DriverType.Warp, DeviceCreationFlags.BgraSupport, [],
            out ID3D11Device? device, out ID3D11DeviceContext? context).CheckError();
        (_device, _context) = (device!, context!);
        _renderer = new AmbientRenderer(_device, _context);
    }

    public void Dispose()
    {
        _renderer.Dispose();
        _context.Dispose();
        _device.Dispose();
    }

    private ID3D11Texture2D Texture(int width, int height, ResourceUsage usage, BindFlags bind, CpuAccessFlags cpu) =>
        _device.CreateTexture2D(new Texture2DDescription(
            Format.B8G8R8A8_UNorm, (uint)width, (uint)height, 1, 1, bind, usage, cpu));

    private void SetPicture(byte[] pixels, int width, int height, float sigma = 0)
    {
        using var texture = Texture(width, height, ResourceUsage.Default, BindFlags.ShaderResource, CpuAccessFlags.None);
        _context.UpdateSubresource(pixels, texture, 0, (uint)width * 4, 0);
        using var view = _device.CreateShaderResourceView(texture);
        _renderer.SetPicture(view, sigma);
    }

    private byte[] Draw(Effect effect, Side side, int width, int height, float brightness = 1)
    {
        using var output = Texture(width, height, ResourceUsage.Default, BindFlags.RenderTarget, CpuAccessFlags.None);
        using var target = _device.CreateRenderTargetView(output);
        _renderer.Render(target, effect, side, brightness);
        using var staging = Texture(width, height, ResourceUsage.Staging, BindFlags.None, CpuAccessFlags.Read);
        _context.CopyResource(staging, output);
        var map = _context.Map(staging, 0, MapMode.Read);
        var result = new byte[width * height * 4];
        for (int y = 0; y < height; y++)
            Marshal.Copy(map.DataPointer + y * (int)map.RowPitch, result, y * width * 4, width * 4);
        _context.Unmap(staging, 0);
        return result;
    }

    private byte[] Render(Effect effect, Side side, Func<int, (byte B, byte R)> column, float brightness = 1)
    {
        var pixels = new byte[W * H * 4];
        for (int i = 0; i < W * H; i++)
            (pixels[i * 4], pixels[i * 4 + 2]) = column(i % W);
        _renderer.Resize(W, H);
        SetPicture(pixels, W, H);
        _renderer.Approach(1);
        return Draw(effect, side, W, H, brightness);
    }

    // 左半蓝、右半红
    private static (byte B, byte R) Split(int x) => x < W / 2 ? ((byte)200, (byte)0) : ((byte)0, (byte)200);

    [Fact]
    public void MirrorPutsMainScreenEdgeNextToMainScreen()
    {
        // 左侧屏幕的右边缘应当是主屏左边缘的颜色（蓝）
        var image = Render(Effect.Mirror, Side.Left, Split, 0.5f);
        Assert.Equal(100, image[(W - 1) * 4]);
        Assert.Equal(0, image[(W - 1) * 4 + 2]);
        Assert.Equal(255, image[(W - 1) * 4 + 3]);
    }

    [Theory]
    [InlineData(Side.Left)]
    [InlineData(Side.Right)]
    public void MirrorFadesToBlackAwayFromMainScreen(Side side)
    {
        var image = Render(Effect.Mirror, side, _ => (200, 200));
        // 从紧贴主屏的一列开始，向外排列
        var row = Enumerable.Range(0, W).Select(i => image[(side == Side.Left ? W - 1 - i : i) * 4]).ToArray();

        Assert.Equal(200, row[0]);
        Assert.Equal(row.OrderByDescending(v => v), row);
        Assert.InRange(row[W / 2], 0, 40);
        Assert.All(row[(W * 7 / 10)..], v => Assert.Equal(0, v));
    }

    [Fact]
    public void UnblurredMirrorIsAnExactReflection()
    {
        // 靠近主屏的几列几乎不变暗，可以直接和左右翻转的原图比较；上下不能颠倒
        var pixels = new byte[W * H * 4];
        for (int i = 0; i < W * H; i++)
            pixels[i * 4] = (byte)(i * 37 % 251);
        _renderer.Resize(W, H);
        SetPicture(pixels, W, H);
        _renderer.Approach(1);
        var image = Draw(Effect.Mirror, Side.Right, W, H);
        for (int y = 0; y < H; y++)
            Assert.Equal(pixels[(y * W + W - 1) * 4], image[y * W * 4]);
    }

    [Fact]
    public void GlowUsesFacingEdgeAndFadesOut()
    {
        var left = Render(Effect.Theater, Side.Left, Split);
        Assert.Equal(200, left[(W - 1) * 4]);
        Assert.Equal(0, left[0]);

        var right = Render(Effect.Theater, Side.Right, Split);
        Assert.Equal(200, right[2]);
        Assert.Equal(0, right[(W - 1) * 4 + 2]);
    }

    [Fact]
    public void ApproachMovesPartOfTheWay()
    {
        Render(Effect.Theater, Side.Right, _ => (0, 0));
        SetPicture(Enumerable.Repeat((byte)200, W * H * 4).ToArray(), W, H);
        _renderer.Approach(0.3f);
        Assert.InRange(Draw(Effect.Mirror, Side.Right, W, H)[0], 59, 61);
        _renderer.Approach(0.3f);
        Assert.InRange(Draw(Effect.Mirror, Side.Right, W, H)[0], 101, 103);
    }

    [Theory]
    [InlineData(0.7f)]
    [InlineData(2)]
    [InlineData(4.5f)]
    [InlineData(13.6f)]
    public void BlurSpreadsAnEdgeByTheRequestedAmount(float sigma)
    {
        // 模糊一条黑白分界线，相邻两列的差就是模糊核；上下方向用转置的图检查
        foreach (bool vertical in new[] { false, true })
        {
            const int size = 120, edge = 90; // 分界线靠近主屏一侧，那里还没有变暗
            var pixels = new byte[size * size * 4];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                pixels[(y * size + x) * 4] = (byte)((vertical ? y : x) < edge ? 255 : 0);
            _renderer.Resize(size, size);
            SetPicture(pixels, size, size, sigma);
            _renderer.Approach(1);
            // 剧场和镜像都会变暗，所以取镜像里靠近主屏、几乎不变暗的一列；左右方向则除以变暗的比例
            var image = Draw(Effect.Mirror, Side.Right, size, size);
            var flat = Enumerable.Repeat((byte)255, size * size * 4).ToArray();
            SetPicture(flat, size, size);
            _renderer.Approach(1);
            var fade = Draw(Effect.Mirror, Side.Right, size, size);
            // 分界线两侧 sigma 处的亮度应为 84% 和 16%
            double At(double offset)
            {
                double position = edge - 0.5 + offset;
                int low = (int)Math.Floor(position);
                double Value(int i)
                {
                    int at = vertical ? i * size * 4 : (size - 1 - i) * 4;
                    return image[at] / (double)Math.Max((byte)1, fade[at]);
                }
                return Value(low) + (Value(low + 1) - Value(low)) * (position - low);
            }
            Assert.Equal(0.5, At(0), 0.03);
            Assert.Equal(0.159, At(sigma), 0.045);
            Assert.Equal(0.841, At(-sigma), 0.045);
        }
    }
}

public class ProtocolTests
{
    [Fact]
    public void ParsesConfigFromFrontend()
    {
        var command = Protocol.Parse("""
            {"type":"config","config":{"auto":true,"opacity":70,"effect":"theater","mirrorBlur":80,"autoFullscreen":false,
             "apps":[{"exe":"vlc.exe","fullscreen":"theater","windowed":"mirror"},{"exe":"game.exe"}],
             "displays":{"A":{"enabled":false,"opacity":null},"B":{"opacity":30}}}}
            """)!;
        var config = command.Config!;
        Assert.True(config.Auto);
        Assert.Equal(80, config.MirrorBlur);
        Assert.Equal(Effect.Theater, config.Effect);
        Assert.Equal(new AppRule("vlc.exe", AppMode.Theater, AppMode.Mirror), config.Apps[0]);
        Assert.Equal(new AppRule("game.exe", AppMode.Dim, AppMode.Off), config.Apps[1]);
        Assert.False(config.AutoFullscreen);
        Assert.False(config.ForDisplay("A").Enabled);
        Assert.True(config.ForDisplay("B").Enabled);
        Assert.Equal(30, config.ForDisplay("B").Opacity);
        Assert.Null(config.ForDisplay("unknown").Opacity);
    }
}

public class OverlayOpacityTests
{
    [Fact]
    public void GlowModesAreFullyOpaqueUnlessTheScreenIsDisabled()
    {
        var config = new EngineConfig
        {
            Opacity = 40,
            Displays = new Dictionary<string, DisplaySettings> { ["own"] = new(true, 20), ["off"] = new(false) },
        };
        Assert.Equal(0.4, config.OverlayOpacity("any", Effect.None));
        Assert.Equal(0.2, config.OverlayOpacity("own", Effect.None));
        foreach (var effect in new[] { Effect.Mirror, Effect.Theater })
        {
            Assert.Equal(1, config.OverlayOpacity("any", effect));
            Assert.Equal(1, config.OverlayOpacity("own", effect));
            Assert.Equal(0, config.OverlayOpacity("off", effect));
        }
    }
}

public class EasingTests
{
    [Fact]
    public void StartsAtFromAndEndsExactlyAtTarget()
    {
        Assert.Equal(0.2, Easing.Interpolate(0.2, 0.8, 0), 6);
        Assert.Equal(0.8, Easing.Interpolate(0.2, 0.8, 1));
        Assert.Equal(0.8, Easing.Interpolate(0.2, 0.8, 5));
        Assert.InRange(Easing.Interpolate(0.2, 0.8, 0.5), 0.5, 0.8);
    }
}
