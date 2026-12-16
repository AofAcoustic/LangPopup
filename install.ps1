$ErrorActionPreference = 'Stop'
$dest = Join-Path $env:USERPROFILE 'LangPopup'
New-Item -ItemType Directory -Force $dest | Out-Null

if (-not (Test-Path (Join-Path $PSScriptRoot 'LangPopup.exe'))) { & (Join-Path $PSScriptRoot 'build.ps1') }

# stop any running copy so the exe can be replaced
Get-Process LangPopup -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 300

Copy-Item (Join-Path $PSScriptRoot 'LangPopup.exe') $dest -Force
Copy-Item (Join-Path $PSScriptRoot 'LangPopup.cs') $dest -Force
$exe = Join-Path $dest 'LangPopup.exe'

$startup = [Environment]::GetFolderPath('Startup')
$lnk = Join-Path $startup 'LangPopup.lnk'
$sh = New-Object -ComObject WScript.Shell
$s = $sh.CreateShortcut($lnk)
$s.TargetPath = $exe
$s.WorkingDirectory = $dest
$s.Description = 'Show a badge when the keyboard language changes'
$s.Save()

Start-Process $exe
Write-Host "Installed to $exe"
Write-Host "Startup shortcut: $lnk"
