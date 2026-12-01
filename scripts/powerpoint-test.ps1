$ErrorActionPreference = 'Stop'
if (Get-Process POWERPNT -ErrorAction SilentlyContinue) {
    throw 'Close existing PowerPoint sessions before running this isolated projection test.'
}
if ($null -eq ('ScoreboardProjection.Native' -as [type])) {
    Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
namespace ScoreboardProjection {
    public static class Native {
        [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr window, uint command);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] public static extern IntPtr GetTopWindow(IntPtr window);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr window, System.Text.StringBuilder value, int size);
    }
}
"@
}

$exe = (Resolve-Path (Join-Path $PSScriptRoot '../artifacts/publish/ClassroomScoreboard.exe')).Path
$artifactsPath = Split-Path (Split-Path $exe -Parent) -Parent
$testDirectory = (New-Item -ItemType Directory (Join-Path $artifactsPath "powerpoint-$([guid]::NewGuid().ToString('N'))")).FullName
$powerpoint = $presentation = $show = $scoreboard = $null
function Find-PowerPointWindow([bool]$slideShow) {
    $officeId = (Get-Process POWERPNT | Select-Object -First 1).Id
    for ($handle = [ScoreboardProjection.Native]::GetTopWindow([IntPtr]::Zero); $handle -ne [IntPtr]::Zero; $handle = [ScoreboardProjection.Native]::GetWindow($handle, 2)) {
        [uint32]$owner = 0
        $null = [ScoreboardProjection.Native]::GetWindowThreadProcessId($handle, [ref]$owner)
        if ($owner -ne $officeId -or ![ScoreboardProjection.Native]::IsWindowVisible($handle)) { continue }
        $class = [Text.StringBuilder]::new(256)
        $null = [ScoreboardProjection.Native]::GetClassName($handle, $class, $class.Capacity)
        if ($slideShow -and $class.ToString() -eq 'screenClass') { return $handle }
        if (!$slideShow -and $class.ToString() -eq 'PPTFrameClass') { return $handle }
    }
    throw 'No visible PowerPoint window matched the requested mode.'
}
function Assert-Overlay([IntPtr]$target, [string]$mode) {
    if ($target -eq [IntPtr]::Zero -or ![ScoreboardProjection.Native]::IsWindowVisible($target)) {
        throw "$mode did not create a visible PowerPoint window."
    }
    for ($handle = [ScoreboardProjection.Native]::GetWindow($target, 3); $handle -ne [IntPtr]::Zero; $handle = [ScoreboardProjection.Native]::GetWindow($handle, 3)) {
        if ($handle -eq $scoreboard.MainWindowHandle) {
            "PASS $mode | scoreboard HWND precedes PowerPoint HWND in desktop Z order"
            return
        }
    }
    throw "Scoreboard is not above PowerPoint in $mode."
}

try {
    $powerpoint = New-Object -ComObject PowerPoint.Application
    "PowerPoint version $($powerpoint.Version)"
    $powerpoint.Visible = -1
    $presentation = $powerpoint.Presentations.Add(-1)
    $slide = $presentation.Slides.Add(1, 12)
    $shape = $slide.Shapes.AddTextbox(1, 45, 55, 600, 120)
    $shape.TextFrame.TextRange.Text = 'ClassroomScoreboard projection test'
    $editor = $presentation.Windows.Item(1)
    $env:DOTNET_BUNDLE_EXTRACT_BASE_DIR = (New-Item -ItemType Directory -Force (Join-Path $artifactsPath 'extract')).FullName
    $scoreboard = Start-Process $exe -ArgumentList ('--data-directory "{0}"' -f $testDirectory) -PassThru -WindowStyle Normal
    for ($step = 0; $step -lt 60 -and !$scoreboard.HasExited -and $scoreboard.MainWindowHandle -eq [IntPtr]::Zero; $step++) {
        Start-Sleep -Milliseconds 150
        $scoreboard.Refresh()
    }
    if ($scoreboard.MainWindowHandle -eq [IntPtr]::Zero) { throw 'Scoreboard window unavailable.' }
    $editor.Activate()
    Assert-Overlay (Find-PowerPointWindow $false) 'PowerPoint edit'
    $presentation.SlideShowSettings.ShowType = 1
    $presentation.SlideShowSettings.ShowPresenterView = 0
    $show = $presentation.SlideShowSettings.Run()
    Start-Sleep -Milliseconds 700
    if ($show.IsFullScreen -ne -1) { throw "PowerPoint did not enter full-screen mode." }
    Assert-Overlay (Find-PowerPointWindow $true) 'PowerPoint full-screen slideshow'
} finally {
    if ($show) { $show.View.Exit() }
    if ($presentation) { $presentation.Saved = -1; $presentation.Close() }
    if ($powerpoint) { $powerpoint.Quit() }
    if ($scoreboard -and !$scoreboard.HasExited) { $null = $scoreboard.CloseMainWindow() }
}
