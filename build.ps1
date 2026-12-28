<#
.SYNOPSIS
    Builds KidsGamesBrowser.exe using Windows' built-in .NET Framework 4.x C# compiler
    and the official Microsoft.Web.WebView2 NuGet package (zero SDK install required).

.EXAMPLE
    .\build.ps1
#>

[CmdletBinding()]
param(
    [string]$WebView2Version = "1.0.2903.40"
)

$ErrorActionPreference = "Stop"

$root = $PSScriptRoot
$pkgDir = Join-Path $root "packages\Microsoft.Web.WebView2.$WebView2Version"
$distDir = Join-Path $root "dist"
$appDir = Join-Path $distDir "KidsGamesBrowser"
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"

if (-not (Test-Path $csc)) {
    throw "Could not find Windows C# compiler at $csc"
}

# 1. Fetch Microsoft.Web.WebView2 NuGet package if not already cached
$coreDll = Join-Path $pkgDir "lib\net462\Microsoft.Web.WebView2.Core.dll"
$wfDll   = Join-Path $pkgDir "lib\net462\Microsoft.Web.WebView2.WinForms.dll"
$loader  = Join-Path $pkgDir "runtimes\win-x64\native\WebView2Loader.dll"

if (-not ((Test-Path $coreDll) -and (Test-Path $wfDll) -and (Test-Path $loader))) {
    Write-Host "==> Downloading Microsoft.Web.WebView2 $WebView2Version from NuGet..." -ForegroundColor Cyan
    New-Item -ItemType Directory -Force -Path $pkgDir | Out-Null
    $nupkgZip = Join-Path $root "packages\webview2-$WebView2Version.zip"
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    $url = "https://www.nuget.org/api/v2/package/Microsoft.Web.WebView2/$WebView2Version"
    Invoke-WebRequest -Uri $url -OutFile $nupkgZip -UseBasicParsing
    Expand-Archive -Path $nupkgZip -DestinationPath $pkgDir -Force
    Remove-Item -Path $nupkgZip -Force -ErrorAction SilentlyContinue
}

foreach ($req in @($coreDll, $wfDll, $loader)) {
    if (-not (Test-Path $req)) {
        throw "Expected WebView2 file missing after extraction: $req"
    }
}

# 2. Prepare output directory
if (Test-Path $appDir) {
    Remove-Item -Path $appDir -Recurse -Force
}
New-Item -ItemType Directory -Force -Path $appDir | Out-Null

# 3. Compile KidsGamesBrowser.exe
$exePath = Join-Path $appDir "KidsGamesBrowser.exe"
$srcFile = Join-Path $root "src\Program.cs"
$iconFile = Join-Path $root "assets\app.ico"
$manifestFile = Join-Path $root "app.manifest"

Write-Host "==> Compiling KidsGamesBrowser.exe..." -ForegroundColor Cyan
$cscArgs = @(
    "/nologo",
    "/target:winexe",
    "/platform:x64",
    "/optimize+",
    "/out:$exePath",
    "/win32manifest:$manifestFile",
    "/reference:System.dll",
    "/reference:System.Core.dll",
    "/reference:System.Drawing.dll",
    "/reference:System.Net.Http.dll",
    "/reference:System.Windows.Forms.dll",
    "/reference:$coreDll",
    "/reference:$wfDll"
)
if (Test-Path $iconFile) {
    $cscArgs += "/win32icon:$iconFile"
}
$cscArgs += $srcFile

& $csc @cscArgs
if ($LASTEXITCODE -ne 0) {
    throw "C# compilation failed with exit code $LASTEXITCODE"
}

# 4. Copy required WebView2 runtime bindings next to the exe
Copy-Item -Path $coreDll -Destination $appDir -Force
Copy-Item -Path $wfDll   -Destination $appDir -Force
Copy-Item -Path $loader  -Destination $appDir -Force
if (Test-Path $iconFile) {
    Copy-Item -Path $iconFile -Destination $appDir -Force
}

# 5. Create portable ZIP archive for GitHub Releases
$zipPath = Join-Path $distDir "KidsGamesBrowser-Windows.zip"
if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
Write-Host "==> Packaging $zipPath..." -ForegroundColor Cyan
Compress-Archive -Path (Join-Path $appDir "*") -DestinationPath $zipPath -Force

# 6. Build Inno Setup installer if ISCC is available (e.g., on GitHub Actions or if installed locally)
$iscc = Get-Command iscc -ErrorAction SilentlyContinue
if (-not $iscc) {
    $defaultIscc = "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
    if (Test-Path $defaultIscc) { $iscc = Get-Item $defaultIscc }
}
$issFile = Join-Path $root "installer\KidsGamesBrowser.iss"
if ($iscc -and (Test-Path $issFile)) {
    Write-Host "==> Building Windows Installer (Inno Setup)..." -ForegroundColor Cyan
    $isccExe = if ($iscc.Source) { $iscc.Source } else { $iscc.FullName }
    & $isccExe $issFile
    if ($LASTEXITCODE -ne 0) {
        throw "Inno Setup failed with exit code $LASTEXITCODE"
    }
}

Write-Host ""
Write-Host "Build succeeded!" -ForegroundColor Green
Get-ChildItem -Path $distDir -File | Select-Object Name, @{Name="KB";Expression={[math]::Round($_.Length/1KB, 1)}} | Format-Table -AutoSize
Write-Output "App folder: $appDir"
