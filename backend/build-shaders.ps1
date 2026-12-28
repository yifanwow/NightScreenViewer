# Compiles src\Ambient\Shaders\Ambient.hlsl to the .cso files embedded in the backend.
# Uses the compiler that ships with Windows, so no SDK is needed.
# Keep this file ASCII: Windows PowerShell 5.1 misreads UTF-8 without BOM.
$ErrorActionPreference = 'Stop'
Add-Type -Namespace Native -Name Compiler -MemberDefinition @'
[DllImport("d3dcompiler_47.dll", CharSet = CharSet.Ansi)]
public static extern int D3DCompile(byte[] source, IntPtr length, string name, IntPtr defines, IntPtr include,
    string entry, string target, uint flags1, uint flags2, out IntPtr code, out IntPtr errors);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate IntPtr Getter(IntPtr self);
// ID3DBlob: slot 3 = GetBufferPointer, slot 4 = GetBufferSize
static IntPtr Call(IntPtr blob, int slot) {
    IntPtr method = Marshal.ReadIntPtr(Marshal.ReadIntPtr(blob), slot * IntPtr.Size);
    return ((Getter)Marshal.GetDelegateForFunctionPointer(method, typeof(Getter)))(blob);
}
public static byte[] Read(IntPtr blob) {
    byte[] data = new byte[(int)Call(blob, 4)];
    Marshal.Copy(Call(blob, 3), data, 0, data.Length);
    Marshal.Release(blob);
    return data;
}
'@
$dir = Join-Path $PSScriptRoot 'NightScreenViewerBackend\src\Ambient\Shaders'
$source = [System.IO.File]::ReadAllBytes("$dir\Ambient.hlsl")
$optimize = 0x8000 # D3DCOMPILE_OPTIMIZATION_LEVEL3
foreach ($shader in @('Fullscreen', 'vs_4_0'), @('Blur', 'ps_4_0'), @('Mirror', 'ps_4_0'), @('Glow', 'ps_4_0')) {
    $code = $errors = [IntPtr]::Zero
    $result = [Native.Compiler]::D3DCompile($source, [IntPtr]$source.Length, 'Ambient.hlsl', [IntPtr]::Zero,
        [IntPtr]::Zero, $shader[0], $shader[1], $optimize, 0, [ref]$code, [ref]$errors)
    if ($errors -ne [IntPtr]::Zero) { [Text.Encoding]::ASCII.GetString([Native.Compiler]::Read($errors)) }
    if ($result -ne 0) { throw "$($shader[0]) failed to compile" }
    [System.IO.File]::WriteAllBytes("$dir\$($shader[0]).cso", [Native.Compiler]::Read($code))
}
"Built $dir"
