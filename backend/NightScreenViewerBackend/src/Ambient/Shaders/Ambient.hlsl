// 改动后运行 backend/build-shaders.ps1，重新生成同目录下的 .cso（程序里嵌入的是 .cso）。

cbuffer Params : register(b0)
{
    float2 Size;        // 画面宽高（像素）
    float2 Step;        // 模糊方向上一个像素的纹理坐标
    float CenterWeight;
    float TapCount;
    float Brightness;
    float MainOnRight;  // 1 = 主屏在这块副屏的右边
    float4 Taps[32];    // x = 离中心多少像素，y = 权重
};

Texture2D<float4> Source : register(t0);
SamplerState Linear : register(s0); // 双线性，边缘按最近像素延伸

static const float EdgeFraction = 0.15; // 剧场模式取主屏边缘 15% 的颜色
static const float MirrorReach = 0.65;  // 镜像的光在副屏宽度的 65% 处完全消失

// 一个盖住整个画面的三角形
float4 Fullscreen(uint id : SV_VertexID) : SV_Position
{
    return float4(id == 1 ? 3 : -1, id == 2 ? -3 : 1, 0, 1);
}

// 沿一个方向的高斯模糊；TapCount 为 0 时就是原样复制
float4 Blur(float4 position : SV_Position) : SV_Target
{
    float2 uv = position.xy / Size;
    float3 color = Source.SampleLevel(Linear, uv, 0).rgb * CenterWeight;
    for (int i = 0; i < (int)TapCount; i++)
    {
        float2 offset = Step * Taps[i].x;
        color += (Source.SampleLevel(Linear, uv + offset, 0).rgb
            + Source.SampleLevel(Linear, uv - offset, 0).rgb) * Taps[i].y;
    }
    return float4(color, 1);
}

// 到主屏一侧的距离：0 为紧贴主屏，1 为最远端
float Distance(float x)
{
    return (MainOnRight > 0.5 ? Size.x - 1 - x : x) / max(1, Size.x - 1);
}

// 主屏的倒影：左右翻转，使靠近主屏的一侧与主屏边缘的颜色相接，并随距离平滑变暗，
// 到副屏中间已接近全黑
float4 Mirror(float4 position : SV_Position) : SV_Target
{
    int2 pixel = int2(position.xy);
    float3 color = Source.Load(int3((int)Size.x - 1 - pixel.x, pixel.y, 0)).rgb;
    float fade = 1 - smoothstep(0, 1, Distance(pixel.x) / MirrorReach); // 两端都没有明显边界
    return float4(color * fade * Brightness, 1);
}

// 主屏边缘的颜色向外发散，越远越暗，像屏幕发出的光照在墙上
float4 Glow(float4 position : SV_Position) : SV_Target
{
    float edge = max(1, floor(Size.x * EdgeFraction));
    float first = MainOnRight > 0.5 ? 0 : Size.x - edge;
    int count = (int)min(edge, 16);
    float3 color = 0;
    for (int i = 0; i < count; i++)
        color += Source.SampleLevel(Linear, float2(first + (i + 0.5) * edge / count, position.y) / Size, 0).rgb;
    float falloff = 1 - Distance(floor(position.x));
    return float4(color / count * falloff * falloff * Brightness, 1);
}
