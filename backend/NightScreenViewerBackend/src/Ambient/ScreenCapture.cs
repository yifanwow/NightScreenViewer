using SharpGen.Runtime;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using static Vortice.Direct3D11.D3D11;
using static Vortice.DXGI.DXGI;

namespace NightScreenViewerBackend;

/// <summary>
/// 用 Desktop Duplication 抓取一块屏幕，并由显卡缩小（mipmap）到需要的大小。
/// 画面始终留在显存里。
/// </summary>
internal sealed class ScreenCapture : IDisposable
{
    private readonly IDXGIFactory2 _factory;
    private readonly ID3D11Device _device;
    private readonly ID3D11DeviceContext _context;
    private readonly IDXGIOutputDuplication _duplication;
    private ID3D11Texture2D? _mips;
    private ID3D11ShaderResourceView? _mipsView;
    private ID3D11ShaderResourceView? _picture;
    private readonly int _coarsest;
    private readonly int _screenHeight;
    private int _level = -1;

    public int ScreenWidth { get; }
    public int Width { get; private set; }
    public int Height { get; private set; }

    public ScreenCapture(string deviceName)
    {
        _factory = CreateDXGIFactory1<IDXGIFactory2>();
        try
        {
            (IDXGIAdapter1 adapter, IDXGIOutput1 output) = FindOutput(_factory, deviceName);
            using (adapter)
            using (output)
            {
                D3D11CreateDevice(adapter, DriverType.Unknown, DeviceCreationFlags.BgraSupport,
                    [], out ID3D11Device? device, out ID3D11DeviceContext? context).CheckError();
                _device = device!;
                _context = context!;
                _duplication = output.DuplicateOutput(_device);
            }
        }
        catch
        {
            _context?.Dispose();
            _device?.Dispose();
            _factory.Dispose();
            throw;
        }

        var mode = _duplication.Description.ModeDescription;
        ScreenWidth = (int)mode.Width;
        _screenHeight = (int)mode.Height;
        _coarsest = AmbientImage.CoarsestLevel(ScreenWidth);
    }

    /// <summary>设置缩小的级数，抓取第一帧之前必须调用。没有变化时返回 false。</summary>
    public bool SetLevel(int level)
    {
        if (level == _level)
            return false;
        _level = level;
        Width = Math.Max(1, ScreenWidth >> level);
        Height = Math.Max(1, _screenHeight >> level);
        _picture?.Dispose();
        _picture = null;
        return true;
    }

    private static (IDXGIAdapter1, IDXGIOutput1) FindOutput(IDXGIFactory2 factory, string deviceName)
    {
        for (uint a = 0; factory.EnumAdapters1(a, out var adapter).Success; a++)
        {
            for (uint o = 0; adapter.EnumOutputs(o, out var output).Success; o++)
            {
                using (output)
                {
                    if (output.Description.DeviceName == deviceName)
                        return (adapter, output.QueryInterface<IDXGIOutput1>());
                }
            }
            adapter.Dispose();
        }
        throw new InvalidOperationException($"Display {deviceName} not found.");
    }

    public AmbientRenderer CreateRenderer() => new(_device, _context);

    /// <summary>最近一帧缩小后的画面，必须先抓到过一帧。</summary>
    public ID3D11ShaderResourceView Picture =>
        _picture ??= _device.CreateShaderResourceView(_mips!, new ShaderResourceViewDescription(
            _mips!, ShaderResourceViewDimension.Texture2D, Format.B8G8R8A8_UNorm, (uint)_level, 1));

    /// <summary>更新 <see cref="Picture"/>。画面在超时前没有变化时返回 false。</summary>
    public bool TryGetFrame(int timeoutMs)
    {
        var result = _duplication.AcquireNextFrame((uint)timeoutMs, out var info, out var resource);
        if (result == Vortice.DXGI.ResultCode.WaitTimeout)
            return false;
        result.CheckError();
        try
        {
            using (resource)
            {
                if (info.LastPresentTime == 0)
                    return false; // 只有鼠标移动
                using var texture = resource!.QueryInterface<ID3D11Texture2D>();
                Downscale(texture);
            }
        }
        finally
        {
            _duplication.ReleaseFrame();
        }
        return true;
    }

    private void Downscale(ID3D11Texture2D frame)
    {
        if (_mips is null)
        {
            var desc = frame.Description;
            desc.MipLevels = (uint)_coarsest + 1;
            desc.ArraySize = 1;
            desc.Usage = ResourceUsage.Default;
            desc.BindFlags = BindFlags.RenderTarget | BindFlags.ShaderResource;
            desc.CPUAccessFlags = CpuAccessFlags.None;
            desc.MiscFlags = ResourceOptionFlags.GenerateMips;
            _mips = _device.CreateTexture2D(desc);
            _mipsView = _device.CreateShaderResourceView(_mips);
        }
        _context.CopySubresourceRegion(_mips, 0, 0, 0, 0, frame, 0);
        _context.GenerateMips(_mipsView!);
    }

    public AmbientSurface CreateSurface(IntPtr window) =>
        new(_factory, _device, _context, window, Width, Height);

    public void Dispose()
    {
        _mipsView?.Dispose();
        _mips?.Dispose();
        _picture?.Dispose();
        _duplication.Dispose();
        _context.Dispose();
        _device.Dispose();
        _factory.Dispose();
    }
}

/// <summary>窗口上的低分辨率交换链，由 DWM 平滑拉伸到整个窗口。</summary>
internal sealed class AmbientSurface : IDisposable
{
    private readonly IDXGISwapChain1 _swapChain;
    private readonly ID3D11Device _device;
    private readonly ID3D11DeviceContext _context;
    private ID3D11RenderTargetView _target;
    private int _width, _height;

    public AmbientSurface(
        IDXGIFactory2 factory, ID3D11Device device, ID3D11DeviceContext context,
        IntPtr window, int width, int height)
    {
        _device = device;
        _context = context;
        (_width, _height) = (width, height);
        _swapChain = factory.CreateSwapChainForHwnd(device, window, new SwapChainDescription1
        {
            Width = (uint)width,
            Height = (uint)height,
            Format = Format.B8G8R8A8_UNorm,
            SampleDescription = new SampleDescription(1, 0),
            BufferUsage = Usage.RenderTargetOutput,
            BufferCount = 2,
            Scaling = Scaling.Stretch,
            SwapEffect = SwapEffect.FlipSequential,
            AlphaMode = AlphaMode.Ignore,
        });
        _target = CreateTarget();
    }

    private ID3D11RenderTargetView CreateTarget()
    {
        using var backBuffer = _swapChain.GetBuffer<ID3D11Texture2D>(0);
        return _device.CreateRenderTargetView(backBuffer);
    }

    /// <summary>由 draw 画好内容后显示。</summary>
    public void Present(int width, int height, Action<ID3D11RenderTargetView> draw)
    {
        if (width != _width || height != _height)
        {
            _target.Dispose(); // 还有引用时不能改变大小
            _swapChain.ResizeBuffers(2, (uint)width, (uint)height, Format.B8G8R8A8_UNorm, SwapChainFlags.None)
                .CheckError();
            _target = CreateTarget();
            (_width, _height) = (width, height);
        }
        draw(_target);
        _swapChain.Present(0, PresentFlags.None);
    }

    public void Dispose()
    {
        _target.Dispose();
        _swapChain.Dispose();
        _context.ClearState();
        _context.Flush(); // 延迟销毁的交换链需要 Flush 才会真正释放
    }
}
