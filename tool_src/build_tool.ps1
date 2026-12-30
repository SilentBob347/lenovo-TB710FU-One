# Compile TB710FU_OneUI9_Tool.cs into a standalone single-file Windows .exe (.NET Framework 4.x)
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$src = Join-Path $here 'TB710FU_OneUI9_Tool.cs'
$outDir = Join-Path $here 'build'
New-Item -ItemType Directory -Force $outDir | Out-Null
$outExe = Join-Path $outDir 'TB710FU_OneUI9_Tool.exe'

& $csc `
    /nologo `
    /target:winexe `
    /platform:anycpu `
    /optimize+ `
    /utf8output `
    /out:$outExe `
    /r:System.dll `
    /r:System.Core.dll `
    /r:System.Drawing.dll `
    /r:System.Windows.Forms.dll `
    /r:System.Xml.dll `
    /r:System.Management.dll `
    $src

if ($LASTEXITCODE -ne 0) { throw "csc.exe failed ($LASTEXITCODE)" }
$item = Get-Item $outExe
$hash = (Get-FileHash $outExe -Algorithm SHA256).Hash
Write-Host "[PASS] Built $($item.FullName) ($($item.Length) B)"
Write-Host "[PASS] SHA256: $hash"