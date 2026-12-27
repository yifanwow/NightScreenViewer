namespace NightScreenViewerBackend;

/// <summary>
/// 氛围画面的纯计算部分。输入是缩小后的主屏画面（每像素 3 个 float，BGR，0–255），
/// 输出同尺寸的 BGRA。分辨率很低，由 DWM 放大到整块屏幕，所以 CPU 开销可以忽略。
/// </summary>
public static class AmbientImage
{
    private const float EdgeFraction = 0.15f; // 剧场模式取主屏边缘 15% 的颜色

    /// <summary>三次盒式模糊，近似高斯模糊。</summary>
    public static void Blur(float[] image, int width, int height, int radius)
    {
        var temp = new float[image.Length];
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
            RenderMirror(src, width, height, brightness, dst);
    }

    /// <summary>左右翻转，使副屏靠近主屏的一侧与主屏边缘的颜色相接。</summary>
    private static void RenderMirror(float[] src, int width, int height, float brightness, byte[] dst)
    {
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            int from = (y * width + (width - 1 - x)) * 3;
            Write(dst, (y * width + x) * 4, src[from], src[from + 1], src[from + 2], brightness);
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
                float distance = (side == Side.Left ? width - 1 - x : x) / (float)Math.Max(1, width - 1);
                float falloff = (1 - distance) * (1 - distance) * brightness / edge;
                Write(dst, (y * width + x) * 4, b, g, r, falloff);
            }
        }
    }

    private static void Write(byte[] dst, int i, float b, float g, float r, float scale)
    {
        dst[i] = ToByte(b * scale);
        dst[i + 1] = ToByte(g * scale);
        dst[i + 2] = ToByte(r * scale);
        dst[i + 3] = 255;
    }

    private static byte ToByte(float value) => (byte)Math.Clamp(value + 0.5f, 0, 255);
}
