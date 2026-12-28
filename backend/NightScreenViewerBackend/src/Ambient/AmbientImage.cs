namespace NightScreenViewerBackend;

/// <summary>
/// 决定氛围画面怎么处理：用多低的分辨率、模糊多少、变化多快。
/// 画面本身由 <see cref="AmbientRenderer"/> 在显卡上处理。
/// </summary>
public static class AmbientImage
{
    private const int FinestWidth = 640; // 不模糊的镜像使用的最大宽度
    private const int CoarsestWidth = 100; // 剧场和重度模糊的镜像使用的最大宽度
    private const float MaxSigma = 0.17f; // 镜像模糊 100 时的标准差，占画面宽度的比例
    private const float MinSigmaPixels = 2; // 缩小后至少还要模糊这么多，否则放大时看得出方块
    private const float TheaterSigma = 4.5f; // 单位是缩小后的像素

    public const int MaxTaps = 32; // 与 Ambient.hlsl 中 Taps 的长度一致

    /// <summary>画面宽度减半多少次后不超过 maxWidth。</summary>
    private static int LevelFor(int screenWidth, int maxWidth)
    {
        int level = 0;
        while (screenWidth >> level > maxWidth)
            level++;
        return level;
    }

    public static int CoarsestLevel(int screenWidth) => LevelFor(screenWidth, CoarsestWidth);

    /// <summary>
    /// 缩小的级数（每级宽高减半）和缩小后的模糊标准差（像素）。镜像的强度由用户调节：0 能看清画面，
    /// 50 只剩光斑，100 接近一片柔光；低档变化较慢，便于细调。
    /// 剧场模式只取边缘颜色，固定使用较轻的模糊，以保留上下方向的变化。
    /// </summary>
    public static (int Level, float Sigma) BlurPlan(Effect effect, int mirrorBlur, int screenWidth)
    {
        int level = CoarsestLevel(screenWidth);
        if (effect != Effect.Mirror)
            return (level, TheaterSigma);

        float sigma = MaxSigma * MathF.Pow(Math.Clamp(mirrorBlur, 0, 100) / 100f, 1.5f) * screenWidth;
        int finest = LevelFor(screenWidth, FinestWidth);
        while (level > finest && sigma / (1 << level) < MinSigmaPixels)
            level--;
        return (level, sigma / (1 << level));
    }

    /// <summary>
    /// 每帧向新画面靠近的比例。模糊的光效要慢一些以免闪烁；清晰的镜像要快，否则动起来有拖影。
    /// </summary>
    public static float Smoothing(Effect effect, int mirrorBlur) =>
        effect == Effect.Mirror ? Math.Max(0.3f, 0.8f - Math.Max(mirrorBlur, 0) / 60f) : 0.3f;

    /// <summary>从全黑到全白，靠近到相差不足半个灰阶需要的帧数。之后画面不再变化，可以停止重绘。</summary>
    public static int FramesToSettle(float smoothing) =>
        (int)MathF.Ceiling(MathF.Log(0.4f / 255) / MathF.Log(1 - smoothing));

    /// <summary>
    /// 高斯模糊的采样点。相邻两个像素合并成一次双线性采样，次数减半。
    /// 除中心以外，每个采样点在两侧各用一次。
    /// </summary>
    public static (float CenterWeight, (float Offset, float Weight)[] Taps) GaussianTaps(float sigma)
    {
        if (sigma <= 0)
            return (1, []);
        float Weight(int i) => MathF.Exp(-i * i / (2 * sigma * sigma));

        var taps = new (float Offset, float Weight)[Math.Clamp((int)MathF.Ceiling(sigma * 1.75f), 1, MaxTaps)];
        float total = 1;
        for (int i = 0; i < taps.Length; i++)
        {
            int near = i * 2 + 1;
            float a = Weight(near), b = Weight(near + 1);
            taps[i] = (a + b > 0 ? near + b / (a + b) : near, a + b);
            total += (a + b) * 2;
        }
        for (int i = 0; i < taps.Length; i++)
            taps[i].Weight /= total;
        return (1 / total, taps);
    }
}
