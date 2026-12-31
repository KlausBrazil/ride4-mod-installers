# Builds one installer from source and compares it with the published .exe.
#   powershell -ExecutionPolicy Bypass -File build.ps1 -Mod zontes-350e -PublishedExe "C:\path\Instalador RIDE 4 Zontes 350E.exe"
# The icon, images and mod data are read from the resources of the published .exe. It is loaded for reflection only and never executed.
param(
    [Parameter(Mandatory=$true)][ValidateSet('pilotagem-arcade','nmax-160','zontes-350e')][string]$Mod,
    [Parameter(Mandatory=$true)][string]$PublishedExe
)
$ErrorActionPreference = 'Stop'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$src = Join-Path $PSScriptRoot $Mod
$out = Join-Path $PSScriptRoot "build\$Mod"
$res = Join-Path $out 'resources'
New-Item -ItemType Directory -Force $res | Out-Null
$PublishedExe = (Resolve-Path -LiteralPath $PublishedExe).ProviderPath

# 1. Resources of the published file, in their original order
$asm = [Reflection.Assembly]::ReflectionOnlyLoad([IO.File]::ReadAllBytes($PublishedExe))
$names = $asm.GetManifestResourceNames()
foreach ($n in $names) {
    $in = $asm.GetManifestResourceStream($n); $file = [IO.File]::Create((Join-Path $res $n))
    $in.CopyTo($file); $file.Dispose(); $in.Dispose()
}

# 2. Compile with the C# compiler that ships with Windows (.NET Framework 4)
$exe = Join-Path $out ([IO.Path]::GetFileName($PublishedExe))
if ($exe -eq $PublishedExe) { throw 'Keep the published .exe outside the build folder.' }
$a = @('-nologo','-optimize','-target:winexe')
if ($Mod -ne 'pilotagem-arcade') { $a += '-platform:x64' }
$a += '-codepage:65001','-r:System.Windows.Forms.dll','-r:System.Drawing.dll'
if ($Mod -ne 'pilotagem-arcade') { $a += '-r:System.Core.dll' }
$a += "-win32icon:$res\icone.ico","-win32manifest:$src\app.manifest"
foreach ($n in $names) { $a += "-resource:$res\$n,$n" }
$a += "-out:$exe","$src\Instalador.cs","$src\Propriedades.cs"
& $csc $a
if ($LASTEXITCODE) { throw 'Compilation failed' }

# 3. Compare. This compiler writes a build time and a random id into every file, so a few bytes always differ.
Add-Type -TypeDefinition @'
using System.Collections.Generic;
public static class ByteDiff {
    public static string[] Ranges(byte[] a, byte[] b) {
        var r = new List<string>(); int n = System.Math.Min(a.Length, b.Length);
        for (int i = 0; i < n; i++) if (a[i] != b[i]) { int s = i, last = i; while (i < n && i - last <= 16) { if (a[i] != b[i]) last = i; i++; } i = last; r.Add(string.Format("0x{0:X}-0x{1:X}", s, last)); }
        return r.ToArray();
    }
}
'@
$x = [IO.File]::ReadAllBytes($PublishedExe); $y = [IO.File]::ReadAllBytes($exe)
"published: {0} bytes, SHA-256 {1}" -f $x.Length, (Get-FileHash -LiteralPath $PublishedExe).Hash
"rebuilt:   {0} bytes, SHA-256 {1}" -f $y.Length, (Get-FileHash -LiteralPath $exe).Hash
$d = [ByteDiff]::Ranges($x, $y)
"different byte ranges: {0}  {1}" -f $d.Count, ($d -join ', ')
