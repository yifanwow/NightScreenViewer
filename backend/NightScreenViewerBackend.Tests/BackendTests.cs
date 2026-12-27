using System.Drawing;
using NightScreenViewerBackend;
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
    public void ListedAppsUseTheirOwnModeAndTrigger()
    {
        var config = Config(false,
            new AppRule("Game.exe", AppTrigger.Fullscreen, AppMode.Theater),
            new AppRule("vlc.exe", AppTrigger.Focus));
        Assert.Equal(Effect.Theater, AutoRule.Match(config, Window()));
        Assert.Null(AutoRule.Match(config, Window(fullscreen: false)));
        Assert.Null(AutoRule.Match(config, Window(exe: "chrome.exe")));
        Assert.Equal(Effect.None, AutoRule.Match(config, Window(exe: "vlc.exe", fullscreen: false)));
        Assert.Equal(Effect.None, AutoRule.Match(config, Window(exe: "vlc.exe")));
        Assert.Null(AutoRule.Match(config, Window(exe: "vlc.exe", primary: false)));
    }

    [Fact]
    public void AppSetToOffNeverTriggers()
    {
        var config = Config(true, new AppRule("game.exe", AppTrigger.Focus, AppMode.Off));
        Assert.Null(AutoRule.Match(config, Window()));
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
    private const int W = 20, H = 4;

    // 左半蓝、右半红
    private static float[] Split()
    {
        var image = new float[W * H * 3];
        for (int i = 0; i < W * H; i++)
            image[i * 3 + (i % W < W / 2 ? 0 : 2)] = 200;
        return image;
    }

    private static byte[] Render(Effect effect, Side side, float brightness = 1)
    {
        var result = new byte[W * H * 4];
        AmbientImage.Render(effect, side, Split(), W, H, brightness, result);
        return result;
    }

    [Fact]
    public void BlurKeepsFlatImageUnchanged()
    {
        var image = Enumerable.Repeat(100f, W * H * 3).ToArray();
        AmbientImage.Blur(image, new float[image.Length], W, H, 4);
        Assert.All(image, v => Assert.Equal(100f, v, 0.01f));
    }

    [Fact]
    public void MirrorBlurIsAdjustableAndTheaterIsNot()
    {
        Assert.Equal(1, AmbientImage.BlurRadius(Effect.Mirror, 0));
        Assert.Equal(7, AmbientImage.BlurRadius(Effect.Mirror, 50));
        Assert.Equal(13, AmbientImage.BlurRadius(Effect.Mirror, 100));
        Assert.Equal(13, AmbientImage.BlurRadius(Effect.Mirror, 500));
        Assert.Equal(
            AmbientImage.BlurRadius(Effect.Theater, 0), AmbientImage.BlurRadius(Effect.Theater, 100));
    }

    [Fact]
    public void MirrorPutsMainScreenEdgeNextToMainScreen()
    {
        // 左侧屏幕的右边缘应当是主屏左边缘的颜色（蓝）
        var image = Render(Effect.Mirror, Side.Left, 0.5f);
        Assert.Equal(100, image[(W - 1) * 4]);
        Assert.Equal(0, image[(W - 1) * 4 + 2]);
        Assert.Equal(255, image[(W - 1) * 4 + 3]);
    }

    [Theory]
    [InlineData(Side.Left)]
    [InlineData(Side.Right)]
    public void MirrorFadesToBlackAwayFromMainScreen(Side side)
    {
        var white = Enumerable.Repeat(200f, W * H * 3).ToArray();
        var image = new byte[W * H * 4];
        AmbientImage.Render(Effect.Mirror, side, white, W, H, 1, image);
        // 从紧贴主屏的一列开始，向外排列
        var row = Enumerable.Range(0, W).Select(i => image[(side == Side.Left ? W - 1 - i : i) * 4]).ToArray();

        Assert.Equal(200, row[0]);
        Assert.Equal(row.OrderByDescending(v => v), row);
        Assert.InRange(row[W / 2], 0, 40);
        Assert.All(row[(W * 7 / 10)..], v => Assert.Equal(0, v));
    }

    [Fact]
    public void GlowUsesFacingEdgeAndFadesOut()
    {
        var left = Render(Effect.Theater, Side.Left);
        Assert.Equal(200, left[(W - 1) * 4]);
        Assert.Equal(0, left[0]);

        var right = Render(Effect.Theater, Side.Right);
        Assert.Equal(200, right[2]);
        Assert.Equal(0, right[(W - 1) * 4 + 2]);
    }
}

public class ProtocolTests
{
    [Fact]
    public void ParsesConfigFromFrontend()
    {
        var command = Protocol.Parse("""
            {"type":"config","config":{"auto":true,"opacity":70,"effect":"theater","mirrorBlur":80,"autoFullscreen":false,
             "apps":[{"exe":"vlc.exe","trigger":"focus","mode":"mirror"},{"exe":"game.exe"}],
             "displays":{"A":{"enabled":false,"opacity":null},"B":{"opacity":30}}}}
            """)!;
        var config = command.Config!;
        Assert.True(config.Auto);
        Assert.Equal(80, config.MirrorBlur);
        Assert.Equal(Effect.Theater, config.Effect);
        Assert.Equal(AppTrigger.Focus, config.Apps[0].Trigger);
        Assert.Equal(AppMode.Mirror, config.Apps[0].Mode);
        Assert.Equal(AppTrigger.Fullscreen, config.Apps[1].Trigger);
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
