using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Vortice.Mathematics;

namespace NightScreenViewerBackend;

/// <summary>
/// 在显卡上处理氛围画面：模糊、逐帧平滑，再画成镜像或剧场的光。画面全程留在显存里，
/// CPU 只负责下命令。着色器见 Shaders/Ambient.hlsl。
/// </summary>
internal sealed class AmbientRenderer : IDisposable
{
    private readonly ID3D11Device _device;
    private readonly ID3D11DeviceContext _context;
    private readonly ID3D11VertexShader _fullscreen;
    private readonly ID3D11PixelShader _blur, _mirror, _glow;
    private readonly ID3D11SamplerState _linear;
    private readonly ID3D11BlendState _approach;
    private readonly ID3D11Buffer _buffer;
    private readonly float[] _params = new float[8 + AmbientImage.MaxTaps * 4]; // 布局同 Ambient.hlsl 的 Params
    private Layer? _temp, _wanted, _current;
    private int _width, _height;

    public AmbientRenderer(ID3D11Device device, ID3D11DeviceContext context)
    {
        _device = device;
        _context = context;
        _fullscreen = device.CreateVertexShader(LoadShader("Fullscreen"));
        _blur = device.CreatePixelShader(LoadShader("Blur"));
        _mirror = device.CreatePixelShader(LoadShader("Mirror"));
        _glow = device.CreatePixelShader(LoadShader("Glow"));
        _linear = device.CreateSamplerState(new SamplerDescription(
            Filter.MinMagMipLinear, TextureAddressMode.Clamp, TextureAddressMode.Clamp, TextureAddressMode.Clamp));
        // 结果 = 新画面 × 比例 + 原画面 × (1 - 比例)
        _approach = device.CreateBlendState(new BlendDescription(Blend.BlendFactor, Blend.InverseBlendFactor));
        _buffer = device.CreateBuffer(
            new BufferDescription((uint)_params.Length * sizeof(float), BindFlags.ConstantBuffer));
    }

    private static byte[] LoadShader(string name)
    {
        using var stream = typeof(AmbientRenderer).Assembly.GetManifestResourceStream($"{name}.cso")!;
        var code = new byte[stream.Length];
        stream.ReadExactly(code);
        return code;
    }

    /// <summary>改变画面大小，已有的画面会丢失。</summary>
    public void Resize(int width, int height)
    {
        (_width, _height) = (width, height);
        DisposeLayers();
        _temp = new Layer(_device, width, height);
        _wanted = new Layer(_device, width, height);
        _current = new Layer(_device, width, height);
        // 新纹理的内容不确定；万一有无穷大或 NaN，混合时会一直留下来
        _context.ClearRenderTargetView(_current.Target, new Color4(0, 0, 0, 1));
    }

    /// <summary>把一帧画面模糊后作为新的目标画面。</summary>
    public void SetPicture(ID3D11ShaderResourceView picture, float sigma)
    {
        var (center, taps) = AmbientImage.GaussianTaps(sigma);
        _params[4] = center;
        _params[5] = taps.Length;
        for (int i = 0; i < taps.Length; i++)
            (_params[8 + i * 4], _params[9 + i * 4]) = taps[i];

        if (taps.Length == 0)
        {
            Draw(_blur, picture, _wanted!.Target);
            return;
        }
        (_params[2], _params[3]) = (1f / _width, 0);
        Draw(_blur, picture, _temp!.Target);
        (_params[2], _params[3]) = (0, 1f / _height);
        Draw(_blur, _temp.View, _wanted!.Target);
    }

    /// <summary>当前画面向目标画面靠近一步，1 表示直接变成目标画面。</summary>
    public void Approach(float amount)
    {
        (_params[4], _params[5]) = (1, 0); // 原样复制
        _context.OMSetBlendState(_approach, new Color4(amount, amount, amount, amount));
        Draw(_blur, _wanted!.View, _current!.Target);
        _context.OMSetBlendState(null);
    }

    /// <summary>把当前画面画成一块副屏上的光。</summary>
    public void Render(ID3D11RenderTargetView target, Effect effect, Side side, float brightness)
    {
        _params[6] = brightness;
        _params[7] = side == Side.Left ? 1 : 0;
        Draw(effect == Effect.Theater ? _glow : _mirror, _current!.View, target);
    }

    private void Draw(ID3D11PixelShader shader, ID3D11ShaderResourceView source, ID3D11RenderTargetView target)
    {
        (_params[0], _params[1]) = (_width, _height);
        _context.UpdateSubresource(_params, _buffer);
        _context.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        _context.RSSetViewport(0, 0, _width, _height);
        _context.VSSetShader(_fullscreen);
        _context.PSSetShader(shader);
        _context.PSSetConstantBuffer(0, _buffer);
        _context.PSSetSampler(0, _linear);
        _context.OMSetRenderTargets(target);
        _context.PSSetShaderResource(0, source);
        _context.Draw(3, 0);
        // 解除绑定：这一步的输出是下一步的输入，交换链改变大小时也不能还被占用
        _context.PSSetShaderResource(0, null!);
        _context.OMSetRenderTargets((ID3D11RenderTargetView)null!);
    }

    private void DisposeLayers()
    {
        _temp?.Dispose();
        _wanted?.Dispose();
        _current?.Dispose();
    }

    public void Dispose()
    {
        DisposeLayers();
        _buffer.Dispose();
        _approach.Dispose();
        _linear.Dispose();
        _glow.Dispose();
        _mirror.Dispose();
        _blur.Dispose();
        _fullscreen.Dispose();
    }

    /// <summary>一张中间画面。用半精度浮点，否则平滑到最后会因为取整停在半路。</summary>
    private sealed class Layer : IDisposable
    {
        private readonly ID3D11Texture2D _texture;
        public ID3D11RenderTargetView Target { get; }
        public ID3D11ShaderResourceView View { get; }

        public Layer(ID3D11Device device, int width, int height)
        {
            _texture = device.CreateTexture2D(new Texture2DDescription(
                Format.R16G16B16A16_Float, (uint)width, (uint)height, 1, 1,
                BindFlags.RenderTarget | BindFlags.ShaderResource));
            Target = device.CreateRenderTargetView(_texture);
            View = device.CreateShaderResourceView(_texture);
        }

        public void Dispose()
        {
            View.Dispose();
            Target.Dispose();
            _texture.Dispose();
        }
    }
}
