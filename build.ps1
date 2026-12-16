# Builds LangPopup.exe with the C# compiler that ships with Windows (.NET Framework 4.x).
$ErrorActionPreference = 'Stop'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
Push-Location $PSScriptRoot
try {
    & $csc /nologo /codepage:65001 /target:winexe /out:LangPopup.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll LangPopup.cs
    if ($LASTEXITCODE -ne 0) { throw "Build failed" }
    Write-Host "Built $(Join-Path $PSScriptRoot 'LangPopup.exe')"
} finally { Pop-Location }
