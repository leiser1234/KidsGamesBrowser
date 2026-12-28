<#
.SYNOPSIS
    Builds KidsGamesBrowser, uploads the repo to GitHub, and optionally publishes a Release tag.

.EXAMPLE
    .\upload-to-github.ps1

.EXAMPLE
    .\upload-to-github.ps1 -ReleaseTag "v1.0.0"
#>

[CmdletBinding()]
param(
    [string]$Owner = "leiser1234",
    [string]$RepoName = "KidsGamesBrowser",
    [string]$Branch = "main",
    [string]$CommitMessage = "",
    [string]$ReleaseTag = ""
)

$ErrorActionPreference = "Stop"

function Test-NativeCommand {
    param([scriptblock]$Command)
    $prev = $ErrorActionPreference
    $ErrorActionPreference = "Continue"
    try {
        $null = & $Command 2>&1
        return ($LASTEXITCODE -eq 0)
    } finally {
        $ErrorActionPreference = $prev
    }
}

function Get-NativeOutput {
    param([scriptblock]$Command)
    $prev = $ErrorActionPreference
    $ErrorActionPreference = "Continue"
    try {
        $out = & $Command 2>$null
        if ($LASTEXITCODE -eq 0 -and $null -ne $out) {
            return ($out -join "`n").Trim()
        }
        return $null
    } finally {
        $ErrorActionPreference = $prev
    }
}

function Invoke-Step {
    param([string]$Label, [scriptblock]$Action)
    Write-Host "==> $Label" -ForegroundColor Cyan
    $prev = $ErrorActionPreference
    $ErrorActionPreference = "Continue"
    try {
        & $Action
    } finally {
        $ErrorActionPreference = $prev
    }
}

$originalLocation = Get-Location
try {
    Set-Location -Path $PSScriptRoot

    if (-not (Get-Command git -ErrorAction SilentlyContinue)) {
        throw "Git is not installed or not on PATH."
    }

    $hasGh = $null -ne (Get-Command gh -ErrorAction SilentlyContinue)
    $remoteUrl = "https://github.com/$Owner/$RepoName.git"

    if (-not (Test-Path (Join-Path $PSScriptRoot ".git"))) {
        Invoke-Step "Initializing Git repository" {
            git init
            if ($LASTEXITCODE -ne 0) { throw "git init failed." }
            git checkout -B $Branch
            if ($LASTEXITCODE -ne 0) { throw "git checkout failed." }
        }
    }

    if ($hasGh -and (Test-NativeCommand { gh auth status })) {
        $null = Test-NativeCommand { gh auth setup-git }
        if (-not (Test-NativeCommand { gh repo view "$Owner/$RepoName" })) {
            Invoke-Step "Creating public GitHub repository $Owner/$RepoName" {
                gh repo create "$Owner/$RepoName" --public --description "Kid-safe Windows game browser (Edge WebView2) locked to leiser1234 games"
                if ($LASTEXITCODE -ne 0) { throw "gh repo create failed." }
            }
        }
    }

    $existingOrigin = Get-NativeOutput { git remote get-url origin }
    if ([string]::IsNullOrWhiteSpace($existingOrigin)) {
        Invoke-Step "Adding remote 'origin' -> $remoteUrl" {
            git remote add origin $remoteUrl
            if ($LASTEXITCODE -ne 0) { throw "git remote add failed." }
        }
    } elseif ($existingOrigin -ne $remoteUrl) {
        Invoke-Step "Updating remote 'origin' -> $remoteUrl" {
            git remote set-url origin $remoteUrl
            if ($LASTEXITCODE -ne 0) { throw "git remote set-url failed." }
        }
    }

    Invoke-Step "Staging files" {
        git add -A
        if ($LASTEXITCODE -ne 0) { throw "git add failed." }
        git status --short
    }

    if (-not (Test-NativeCommand { git diff --cached --quiet })) {
        if ([string]::IsNullOrWhiteSpace($CommitMessage)) {
            $CommitMessage = "Update $RepoName ($(Get-Date -Format 'yyyy-MM-dd HH:mm'))"
        }
        Invoke-Step "Committing: $CommitMessage" {
            git commit -m $CommitMessage
            if ($LASTEXITCODE -ne 0) { throw "git commit failed." }
        }
    } else {
        Write-Host "No new changes to commit." -ForegroundColor Yellow
    }

    Invoke-Step "Pushing branch '$Branch'" {
        git push -u origin $Branch
        if ($LASTEXITCODE -ne 0) { throw "git push failed." }
    }

    if (-not [string]::IsNullOrWhiteSpace($ReleaseTag)) {
        Invoke-Step "Tagging & pushing $ReleaseTag (triggers GitHub Actions Windows Installer build)" {
            git tag -f $ReleaseTag
            git push -f origin $ReleaseTag
            if ($LASTEXITCODE -ne 0) { throw "git push tag failed." }
        }
        Write-Host "GitHub Actions will now build KidsGamesBrowser-Setup.exe and publish it at:" -ForegroundColor Green
        Write-Host "https://github.com/$Owner/$RepoName/releases/tag/$ReleaseTag"
    }

    Write-Host ""
    Write-Host "Upload complete!" -ForegroundColor Green
    Write-Host "Repository : https://github.com/$Owner/$RepoName"
    Write-Host "Releases   : https://github.com/$Owner/$RepoName/releases/latest"
}
finally {
    Set-Location -Path $originalLocation
}
