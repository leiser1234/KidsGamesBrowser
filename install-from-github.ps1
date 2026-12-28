<#
.SYNOPSIS
    Installs (or updates) Kids Games Browser directly from GitHub Releases on Windows 10/11.

.EXAMPLE
    irm https://raw.githubusercontent.com/leiser1234/KidsGamesBrowser/main/install-from-github.ps1 | iex
#>

$ErrorActionPreference = "Stop"
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$owner = "leiser1234"
$repo = "KidsGamesBrowser"
$zipUrl = "https://github.com/$owner/$repo/releases/latest/download/KidsGamesBrowser-Windows.zip"
$installDir = Join-Path $env:LOCALAPPDATA "Programs\KidsGamesBrowser"
$tempZip = Join-Path $env:TEMP "KidsGamesBrowser-Windows.zip"

Write-Host "==> Downloading Kids Games Browser from GitHub..." -ForegroundColor Cyan
Invoke-WebRequest -Uri $zipUrl -OutFile $tempZip -UseBasicParsing

# Stop running instance if updating
Get-Process -Name "KidsGamesBrowser" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 300

Write-Host "==> Installing to $installDir..." -ForegroundColor Cyan
if (Test-Path $installDir) {
    Remove-Item -Path $installDir -Recurse -Force
}
New-Item -ItemType Directory -Force -Path $installDir | Out-Null
Expand-Archive -Path $tempZip -DestinationPath $installDir -Force
Remove-Item -Path $tempZip -Force -ErrorAction SilentlyContinue

$exePath = Join-Path $installDir "KidsGamesBrowser.exe"
$iconPath = Join-Path $installDir "app.ico"

# Create Desktop and Start Menu shortcuts
$shell = New-Object -ComObject WScript.Shell
$shortcuts = @(
    (Join-Path ([Environment]::GetFolderPath("Desktop")) "Kids Games.lnk"),
    (Join-Path ([Environment]::GetFolderPath("Programs")) "Kids Games.lnk")
)
foreach ($lnkPath in $shortcuts) {
    $sc = $shell.CreateShortcut($lnkPath)
    $sc.TargetPath = $exePath
    $sc.WorkingDirectory = $installDir
    if (Test-Path $iconPath) { $sc.IconLocation = $iconPath }
    $sc.Description = "Kid-safe browser for leiser1234 web games"
    $sc.Save()
}

Write-Host ""
Write-Host "Kids Games Browser installed!" -ForegroundColor Green
Write-Host "Shortcuts added to your Desktop and Start Menu."
Write-Host "Launching Kids Games..." -ForegroundColor Cyan
Start-Process -FilePath $exePath
