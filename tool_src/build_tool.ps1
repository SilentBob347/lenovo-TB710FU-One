# Build TB710FU_OneUI9_Tool.exe from source using Windows built-in .NET Framework 4.x csc.exe
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$src = Join-Path $here 'TB710FU_OneUI9_Tool.cs'
$outExe = Join-Path (Split-Path -Parent $here) 'TB710FU_OneUI9_Tool.exe'

& $csc /nologo /target:winexe /platform:anycpu /optimize+ /utf8output "/out:$outExe" `
    /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Xml.dll /r:System.Management.dll `
    $src
if ($LASTEXITCODE -ne 0) { throw "Build failed with exit code $LASTEXITCODE" }
Write-Host "[PASS] Built: $outExe"
Write-Host "[PASS] SHA256: $((Get-FileHash $outExe -Algorithm SHA256).Hash)"