param([string]$Browser = "$env:ProgramFiles/Google/Chrome/Application/chrome.exe")

$ErrorActionPreference = 'Stop'
$exe = (Resolve-Path (Join-Path $PSScriptRoot '../artifacts/publish/ClassroomScoreboard.exe')).Path
$artifactsPath = Split-Path (Split-Path $exe -Parent) -Parent
$root = (New-Item -ItemType Directory (Join-Path $artifactsPath "browser-$([guid]::NewGuid().ToString('N'))")).FullName
$profile = Join-Path $root 'profile'
$page = Join-Path $root 'test.html'
Set-Content -LiteralPath $page '<!doctype html><title>ClassroomScoreboard Overlay Test</title><h1>Local lesson page</h1>'
$browserProcess = $scoreboard = $null
if ($null -eq ('ScoreboardBrowser.Native' -as [type])) {
    Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
namespace ScoreboardBrowser {
    public static class Native {
        [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr handle, uint command);
    }
}
"@
}

function Wait-Window([Diagnostics.Process]$process) {
    for ($step = 0; $step -lt 70 -and !$process.HasExited; $step++) {
        $process.Refresh()
        if ($process.MainWindowHandle -ne [IntPtr]::Zero -and $process.MainWindowTitle) { return }
        Start-Sleep -Milliseconds 150
    }
    throw "Process $($process.Id) did not open a window."
}
try {
    $env:DOTNET_BUNDLE_EXTRACT_BASE_DIR = Join-Path $root 'bundled'
    $arguments = '--user-data-dir="{0}" --no-first-run --disable-sync --disable-background-networking --new-window "{1}"' -f $profile, ([Uri]$page).AbsoluteUri
    $scoreboard = Start-Process $exe -ArgumentList ('--data-directory "{0}"' -f (Join-Path $root 'data')) -PassThru -WindowStyle Normal
    Wait-Window $scoreboard
    $browserProcess = Start-Process (Resolve-Path $Browser).Path -ArgumentList $arguments -PassThru -WindowStyle Normal
    Wait-Window $browserProcess
    for ($step = 0; $step -lt 50 -and $browserProcess.MainWindowTitle -notlike '*ClassroomScoreboard Overlay Test*'; $step++) {
        Start-Sleep -Milliseconds 140
        $browserProcess.Refresh()
    }
    if ($browserProcess.MainWindowTitle -notlike '*ClassroomScoreboard Overlay Test*') {
        throw "Browser opened an unexpected page ($($browserProcess.MainWindowTitle))."
    }
    $wpfNative = $scoreboard.Modules | Where-Object ModuleName -eq 'wpfgfx_cor3.dll' | Select-Object -First 1
    if (!$wpfNative -or !$wpfNative.FileName.StartsWith($env:DOTNET_BUNDLE_EXTRACT_BASE_DIR, [StringComparison]::OrdinalIgnoreCase)) {
        throw 'Could not confirm that wpfgfx_cor3.dll was loaded from the single-file bundle.'
    }
    "PASS packaged wpfgfx_cor3.dll loaded from the EXE bundle extraction directory"
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = [Security.Principal.WindowsPrincipal]::new($identity)
    "Runner elevated administrator token: $($principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator))"
    for ($upper = [ScoreboardBrowser.Native]::GetWindow($browserProcess.MainWindowHandle, 3); $upper -ne [IntPtr]::Zero; $upper = [ScoreboardBrowser.Native]::GetWindow($upper, 3)) {
        if ($upper -eq $scoreboard.MainWindowHandle) {
            "PASS browser displays offline lesson page beneath the scoreboard ($($browserProcess.MainModule.FileVersionInfo.FileVersion))"
            return
        }
    }
    throw 'Scoreboard was not above the browser.'
} finally {
    if ($scoreboard -and !$scoreboard.HasExited) { $null = $scoreboard.CloseMainWindow() }
    if ($browserProcess -and !$browserProcess.HasExited) { $null = $browserProcess.CloseMainWindow() }
}
