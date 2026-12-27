namespace NightScreenViewerBackend;

/// <summary>
/// 氛围画面的纯计算部分。输入是缩小后的主屏画面（每像素 3 个 float，BGR，0–255），
/// 输出同尺寸的 BGRA。分辨率很低，由 DWM 放大到整块屏幕，所以 CPU 开销可以忽略。
/// </summary>
public static class AmbientImage
{
    private const float EdgeFraction = 0.15f; // 剧场模式取主屏边缘 15% 的颜色
    private const float MirrorReach = 0.65f; // 镜像的光在副屏宽度的 65% 处完全消失

    /// <summary>
    /// 镜像的强度由用户调节：0 还能看出画面轮廓，50 只剩光斑，100 接近一片柔光。
    /// 剧场模式只取边缘颜色，固定使用较小的半径，以保留上下方向的变化。
    /// </summary>
    public static int BlurRadius(Effect effect, int mirrorBlur) =>
        effect == Effect.Mirror ? 1 + (int)MathF.Round(Math.Clamp(mirrorBlur, 0, 100) * 0.12f) : 4;

    /// <summary>三次盒式模糊，近似高斯模糊。</summary>
    /// <param name="temp">与 image 等长的临时空间，由调用方复用。</param>
    public static void Blur(float[] image, float[] temp, int width, int height, int radius)
    {
        for (int pass = 0; pass < 3; pass++)
        {
            BoxBlur(image, temp, height, width, width * 3, 3, radius);
            BoxBlur(temp, image, width, height, 3, width * 3, radius);
        }
    }

    // 沿一个方向做滑动窗口平均，边缘按最近像素延伸
    private static void BoxBlur(
        float[] src, float[] dst, int lines, int length, int lineStride, int step, int radius)
    {
        float scale = 1f / (radius * 2 + 1);
        for (int line = 0; line < lines; line++)
        for (int c = 0; c < 3; c++)
        {
            int start = line * lineStride + c;
            float At(int i) => src[start + Math.Clamp(i, 0, length - 1) * step];

            float sum = 0;
            for (int i = -radius; i <= radius; i++)
                sum += At(i);
            for (int i = 0; i < length; i++)
            {
                dst[start + i * step] = sum * scale;
                sum += At(i + radius + 1) - At(i - radius);
            }
        }
    }

    public static void Render(
        Effect effect, Side side, float[] src, int width, int height, float brightness, byte[] dst)
    {
        if (effect == Effect.Theater)
            RenderGlow(side, src, width, height, brightness, dst);
        else
            RenderMirror(side, src, width, height, brightness, dst);
    }

    /// <summary>
    /// 主屏的倒影：左右翻转，使靠近主屏的一侧与主屏边缘的颜色相接，并随距离平滑变暗，
    /// 到副屏中间已接近全黑。
    /// </summary>
    private static void RenderMirror(
        Side side, float[] src, int width, int height, float brightness, byte[] dst)
    {
        for (int x = 0; x < width; x++)
        {
            float t = Math.Min(Distance(side, x, width) / MirrorReach, 1);
            float scale = (1 - t * t * (3 - 2 * t)) * brightness; // smoothstep，两端都没有明显边界
            for (int y = 0; y < height; y++)
            {
                int from = (y * width + (width - 1 - x)) * 3;
                Write(dst, (y * width + x) * 4, src[from], src[from + 1], src[from + 2], scale);
            }
        }
    }

    /// <summary>主屏边缘的颜色向外发散，越远越暗，像屏幕发出的光照在墙上。</summary>
    private static void RenderGlow(
        Side side, float[] src, int width, int height, float brightness, byte[] dst)
    {
        int edge = Math.Max(1, (int)(width * EdgeFraction));
        int first = side == Side.Left ? 0 : width - edge;
        for (int y = 0; y < height; y++)
        {
            float b = 0, g = 0, r = 0;
            for (int x = first; x < first + edge; x++)
            {
                int i = (y * width + x) * 3;
                b += src[i];
                g += src[i + 1];
                r += src[i + 2];
            }
            for (int x = 0; x < width; x++)
            {
                float distance = Distance(side, x, width);
                float falloff = (1 - distance) * (1 - distance) * brightness / edge;
                Write(dst, (y * width + x) * 4, b, g, r, falloff);
            }
        }
    }

    /// <summary>到主屏一侧的距离：0 为紧贴主屏，1 为最远端。</summary>
    private static float Distance(Side side, int x, int width) =>
        (side == Side.Left ? width - 1 - x : x) / (float)Math.Max(1, width - 1);

    private static void Write(byte[] dst, int i, float b, float g, float r, float scale)
    {
        dst[i] = ToByte(b * scale);
        dst[i + 1] = ToByte(g * scale);
        dst[i + 2] = ToByte(r * scale);
        dst[i + 3] = 255;
    }

    private static byte ToByte(float value) => (byte)Math.Clamp(value + 0.5f, 0, 255);
}
