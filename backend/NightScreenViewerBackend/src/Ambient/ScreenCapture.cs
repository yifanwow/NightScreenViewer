using System.Runtime.InteropServices;
using SharpGen.Runtime;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using static Vortice.Direct3D11.D3D11;
using static Vortice.DXGI.DXGI;

namespace NightScreenViewerBackend;

/// <summary>
/// 用 Desktop Duplication 抓取一块屏幕，并由显卡缩小（mipmap）到 100 像素宽以内再读回，
/// 全分辨率画面始终留在显存里。
/// </summary>
internal sealed class ScreenCapture : IDisposable
{
    private const int MaxWidth = 100;

    private readonly IDXGIFactory2 _factory;
    private readonly ID3D11Device _device;
    private readonly ID3D11DeviceContext _context;
    private readonly IDXGIOutputDuplication _duplication;
    private ID3D11Texture2D? _mips;
    private ID3D11ShaderResourceView? _mipsView;
    private ID3D11Texture2D? _staging;
    private readonly int _level;
    private readonly float[] _pixels; // 每帧复用，避免持续分配内存
    private readonly byte[] _row;

    public int Width { get; }
    public int Height { get; }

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
        int width = (int)mode.Width, height = (int)mode.Height;
        while (width >> _level > MaxWidth)
            _level++;
        Width = Math.Max(1, width >> _level);
        Height = Math.Max(1, height >> _level);
        _pixels = new float[Width * Height * 3];
        _row = new byte[Width * 4];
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

    /// <summary>画面在超时前没有变化时返回 null。返回的数组会被下一帧覆盖。</summary>
    public float[]? TryGetFrame(int timeoutMs)
    {
        var result = _duplication.AcquireNextFrame((uint)timeoutMs, out var info, out var resource);
        if (result == Vortice.DXGI.ResultCode.WaitTimeout)
            return null;
        result.CheckError();
        try
        {
            using (resource)
            {
                if (info.LastPresentTime == 0)
                    return null; // 只有鼠标移动
                using var texture = resource!.QueryInterface<ID3D11Texture2D>();
                Downscale(texture);
            }
        }
        finally
        {
            _duplication.ReleaseFrame();
        }
        return ReadBack();
    }

    private void Downscale(ID3D11Texture2D frame)
    {
        if (_mips is null)
        {
            var desc = frame.Description;
            desc.MipLevels = (uint)_level + 1;
            desc.ArraySize = 1;
            desc.Usage = ResourceUsage.Default;
            desc.BindFlags = BindFlags.RenderTarget | BindFlags.ShaderResource;
            desc.CPUAccessFlags = CpuAccessFlags.None;
            desc.MiscFlags = ResourceOptionFlags.GenerateMips;
            _mips = _device.CreateTexture2D(desc);
            _mipsView = _device.CreateShaderResourceView(_mips);

            desc.Width = (uint)Width;
            desc.Height = (uint)Height;
            desc.MipLevels = 1;
            desc.Usage = ResourceUsage.Staging;
            desc.BindFlags = BindFlags.None;
            desc.CPUAccessFlags = CpuAccessFlags.Read;
            desc.MiscFlags = ResourceOptionFlags.None;
            _staging = _device.CreateTexture2D(desc);
        }
        _context.CopySubresourceRegion(_mips, 0, 0, 0, 0, frame, 0);
        _context.GenerateMips(_mipsView!);
        _context.CopySubresourceRegion(_staging!, 0, 0, 0, 0, _mips, (uint)_level);
    }

    private float[] ReadBack()
    {
        var map = _context.Map(_staging!, 0, MapMode.Read);
        try
        {
            for (int y = 0; y < Height; y++)
            {
                Marshal.Copy(map.DataPointer + y * (int)map.RowPitch, _row, 0, _row.Length);
                for (int x = 0; x < Width; x++)
                for (int c = 0; c < 3; c++)
                    _pixels[(y * Width + x) * 3 + c] = _row[x * 4 + c];
            }
        }
        finally
        {
            _context.Unmap(_staging!, 0);
        }
        return _pixels;
    }

    public AmbientSurface CreateSurface(IntPtr window) =>
        new(_factory, _device, _context, window, Width, Height);

    public void Dispose()
    {
        _mipsView?.Dispose();
        _mips?.Dispose();
        _staging?.Dispose();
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
    private readonly ID3D11DeviceContext _context;
    private readonly ID3D11Texture2D _backBuffer;

    public AmbientSurface(
        IDXGIFactory2 factory, ID3D11Device device, ID3D11DeviceContext context,
        IntPtr window, int width, int height)
    {
        _context = context;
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
        _backBuffer = _swapChain.GetBuffer<ID3D11Texture2D>(0);
    }

    public void Present(byte[] pixels, int stride)
    {
        _context.UpdateSubresource(pixels, _backBuffer, 0, (uint)stride, 0);
        _swapChain.Present(0, PresentFlags.None);
    }

    public void Dispose()
    {
        _backBuffer.Dispose();
        _swapChain.Dispose();
        _context.ClearState();
        _context.Flush(); // 延迟销毁的交换链需要 Flush 才会真正释放
    }
}
