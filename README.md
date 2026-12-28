# Kids Games Browser

A lightweight, kid-safe Windows game browser built on **Microsoft Edge WebView2** that opens directly to [leiser1234's Kids Games frontpage](https://leiser1234.github.io/frontpage/?kids=1) and blocks all other websites.

## Features

- **Locked to your games only:** Strictly allows `https://leiser1234.github.io/*` (and blocks non-game paths like `/androidmp3` and `/sugarwood5`). External links, search engines, GitHub links, popups, and downloads are blocked at the browser engine level.
- **No browser chrome:** No address bar, search bar, tabs, right-click menu, DevTools (`F12`), or browser shortcut escapes.
- **Auto-updating front page:** Opens fresh on launch, refreshes whenever you click **Home**, and silently checks every 60 seconds while sitting on the front page—automatically refreshing the moment new games are pushed (never interrupts an active game).
- **Full Microsoft Edge engine:** Hardware-accelerated WebGL / Three.js, Web Audio, and gamepad support using an isolated WebView2 profile (separate from your personal Edge profile).
- **Simple kid toolbar:** **Home**, **Back**, **Refresh**, and **Fullscreen (`F11`)**.

## Install on Windows 10 / 11

### Option A: One-Click Installer (Recommended)
Download and run **`KidsGamesBrowser-Setup.exe`** from the latest GitHub Release:
- https://github.com/leiser1234/KidsGamesBrowser/releases/latest

No administrator password is required—it installs for the current user and creates Desktop and Start Menu shortcuts.

### Option B: One-Line Command Install (works in Command Prompt or PowerShell)
Open Command Prompt (`cmd`) or PowerShell on any Windows 10/11 PC and run:
```bat
powershell -ExecutionPolicy Bypass -Command "irm https://raw.githubusercontent.com/leiser1234/KidsGamesBrowser/main/install-from-github.ps1 | iex"
```

## Build Locally

No Visual Studio or .NET SDK install is needed—Windows 10/11 includes `csc.exe` (.NET Framework 4.x) and Edge WebView2 Runtime:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

This builds `dist\KidsGamesBrowser\KidsGamesBrowser.exe` and `dist\KidsGamesBrowser-Windows.zip` (and `dist\KidsGamesBrowser-Setup.exe` if Inno Setup 6 is installed).

## Publish a New Release

```powershell
powershell -ExecutionPolicy Bypass -File .\upload-to-github.ps1 -ReleaseTag "v1.0.0"
```

Pushing a `v*` tag triggers GitHub Actions to build `KidsGamesBrowser-Setup.exe` and publish it to GitHub Releases automatically.
