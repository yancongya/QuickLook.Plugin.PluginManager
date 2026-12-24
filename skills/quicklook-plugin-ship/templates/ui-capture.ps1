<#
.SYNOPSIS
  Template: deterministic real-WPF-panel screenshots for README and landing pages.

.DESCRIPTION
  Copy to Scripts/capture-screenshots.ps1 in the plugin repository and replace the
  <...> placeholders / TODO(Fixture) / TODO(Scenarios) blocks.

  Contract:
    - Load Release plugin DLL and mount the real panel off-screen.
    - Use a clean fixture data root under %PUBLIC%\QuickLookScreenshots\<Product>.
    - Fix logical size (default 1000x700), scale (2x -> 2000x1400), theme and locale.
    - Wait for real async work with a pumped DispatcherFrame; never guess with sleeps.
    - Output docs/assets/real-tab-<tab>.<zh|en>.png and validate links with -Check.
    - Keep host-window smoke-test screenshots as acceptance evidence only.
#>
param(
    [ValidateSet('readme')]
    [string]$Preset = 'readme',
    [string]$ProductName = '<Product>',
    [string]$PluginType = '<Namespace>.Plugin',
    [string[]]$Locale = @('zh-CN', 'en-US'),
    [ValidateSet('light', 'dark')]
    [string]$Theme = 'light',
    [int]$Width = 1000,
    [int]$Height = 700,
    [double]$Scale = 2,
    [string]$OutDir = '',
    [string]$FixtureRoot = '',
    [string[]]$Only = @('installed', 'catalog', 'logs', 'repair'),
    [switch]$Check,
    [switch]$KeepFixture
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase
$dispatcher = [System.Windows.Threading.Dispatcher]::CurrentDispatcher
[System.Threading.SynchronizationContext]::SetSynchronizationContext(
    (New-Object System.Windows.Threading.DispatcherSynchronizationContext($dispatcher)))

$repoRoot = Split-Path -Parent $PSScriptRoot
$binDir = Join-Path $repoRoot 'bin\Release'
if ([string]::IsNullOrWhiteSpace($OutDir)) { $OutDir = Join-Path $repoRoot 'docs\assets' }
if ([string]::IsNullOrWhiteSpace($FixtureRoot)) {
    $FixtureRoot = Join-Path (Join-Path $env:PUBLIC 'QuickLookScreenshots') $ProductName
}
$Locale = @($Locale | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim() } | Where-Object { $_ })
$onlyTabs = @($Only | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim().ToLowerInvariant() } | Where-Object { $_ })

function Get-LocaleSuffix([string]$cultureName) {
    if ($cultureName -like 'zh*') { return 'zh' }
    return 'en'
}

function Get-ExpectedShotPaths {
    foreach ($cultureName in $Locale) {
        $suffix = Get-LocaleSuffix $cultureName
        foreach ($name in $onlyTabs) {
            $fileName = "real-tab-$name.$suffix.png"
            [pscustomobject]@{
                Tab = $name
                Culture = $cultureName
                FileName = $fileName
                Path = (Join-Path $OutDir $fileName)
            }
        }
    }
}

function Test-ImageNonBlank([string]$path) {
    $bmp = New-Object System.Drawing.Bitmap $path
    try {
        $seen = New-Object 'System.Collections.Generic.HashSet[int]'
        $stepX = [Math]::Max(1, [int]($bmp.Width / 24))
        $stepY = [Math]::Max(1, [int]($bmp.Height / 24))
        for ($y = 0; $y -lt $bmp.Height; $y += $stepY) {
            for ($x = 0; $x -lt $bmp.Width; $x += $stepX) {
                [void]$seen.Add($bmp.GetPixel($x, $y).ToArgb())
            }
        }
        return ($seen.Count -ge 6)
    } finally {
        $bmp.Dispose()
    }
}

function Invoke-Check {
    Add-Type -AssemblyName System.Drawing
    $pass = 0
    $fail = 0
    foreach ($shot in (Get-ExpectedShotPaths)) {
        if (-not (Test-Path -LiteralPath $shot.Path)) {
            Write-Host ("FAIL  missing  " + $shot.FileName) -ForegroundColor Red
            $fail++
            continue
        }
        $img = [System.Drawing.Image]::FromFile($shot.Path)
        try { $w = $img.Width; $h = $img.Height } finally { $img.Dispose() }
        if ($w -ne [int]($Width * $Scale) -or $h -ne [int]($Height * $Scale)) {
            Write-Host ("FAIL  size     {0} = {1}x{2}" -f $shot.FileName, $w, $h) -ForegroundColor Red
            $fail++
        } elseif (-not (Test-ImageNonBlank $shot.Path)) {
            Write-Host ("FAIL  blank    " + $shot.FileName) -ForegroundColor Red
            $fail++
        } else {
            Write-Host ("PASS  image    {0} ({1}x{2})" -f $shot.FileName, $w, $h) -ForegroundColor Green
            $pass++
        }
    }

    # TODO(Product): assert README.md uses *.en.png, README.zh-CN.md uses *.zh.png,
    # docs/index.html initial src is localized, docs/manager.js builds localized URLs,
    # and none of them still reference the old unlocalized real-tab-<tab>.png names.
    $readmeEn = Join-Path $repoRoot 'README.md'
    $readmeZh = Join-Path $repoRoot 'README.zh-CN.md'
    foreach ($pair in @(
        @{ Path = $readmeEn; Suffix = 'en' },
        @{ Path = $readmeZh; Suffix = 'zh' }
    )) {
        if (-not (Test-Path -LiteralPath $pair.Path)) { continue }
        $text = [System.IO.File]::ReadAllText($pair.Path)
        foreach ($name in $onlyTabs) {
            $needle = "docs/assets/real-tab-$name.$($pair.Suffix).png"
            if ($text -match ([regex]::Escape($needle) + '(?:\?v=[^)\s]+)?')) {
                Write-Host ("PASS  ref      {0} -> {1}" -f (Split-Path -Leaf $pair.Path), $needle) -ForegroundColor Green
                $pass++
            } else {
                Write-Host ("FAIL  ref      {0} -> {1}" -f (Split-Path -Leaf $pair.Path), $needle) -ForegroundColor Red
                $fail++
            }
        }
        foreach ($name in $onlyTabs) {
            $stale = "real-tab-$name.png"
            if ($text.Contains($stale)) {
                Write-Host ("FAIL  stale    {0} still references {1}" -f (Split-Path -Leaf $pair.Path), $stale) -ForegroundColor Red
                $fail++
            }
        }
    }

    Write-Host ''
    Write-Host ("TOTAL pass={0} fail={1}" -f $pass, $fail)
    if ($fail -gt 0) { exit 1 }
    exit 0
}

if ($Check) { Invoke-Check }

if (-not (Test-Path -LiteralPath (Join-Path $binDir '<Product>.dll'))) {
    throw "Build output not found in $binDir. Run Scripts\build.ps1 first."
}
# TODO(Product): load the same dependency assemblies as Scripts/test-host.ps1 / test-cli.ps1.
Get-ChildItem -LiteralPath $binDir -Filter '*.dll' |
    Where-Object { $_.Name -like 'QuickLook.Common.dll' -or $_.Name -like 'Newtonsoft.Json.dll' -or $_.Name -like 'UnblockZoneIdentifier.dll' -or $_.Name -like '<Product>.dll' } |
    ForEach-Object { [System.Reflection.Assembly]::LoadFrom($_.FullName) | Out-Null }

$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
function Write-Utf8([string]$path, [string]$text) {
    $dir = Split-Path -Parent $path
    if ($dir -and -not (Test-Path -LiteralPath $dir)) { New-Item -ItemType Directory -Path $dir -Force | Out-Null }
    [System.IO.File]::WriteAllText($path, $text, $utf8NoBom)
}

function Build-Fixture {
    # TODO(Fixture): create deterministic config/cache/media files and compile tiny
    # versioned fixture DLLs with %WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe.
    # Keep all fixture data inside $FixtureRoot and never touch %APPDATA%.
    throw 'Build-Fixture is not implemented yet. Replace TODO(Fixture).'
}

$script:pumpFrame = $null
$script:pumpTimer = $null
function Pump-Messages([int]$Milliseconds) {
    if ($Milliseconds -le 0) { $Milliseconds = 50 }
    $script:pumpFrame = New-Object System.Windows.Threading.DispatcherFrame
    $script:pumpTimer = New-Object System.Windows.Threading.DispatcherTimer
    $script:pumpTimer.Interval = [TimeSpan]::FromMilliseconds($Milliseconds)
    $script:pumpTimer.Add_Tick({
        $script:pumpTimer.Stop()
        $script:pumpFrame.Continue = $false
    })
    $script:pumpTimer.Start()
    [System.Windows.Threading.Dispatcher]::PushFrame($script:pumpFrame)
}

function Wait-Until([scriptblock]$Condition, [int]$TimeoutMs = 10000) {
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    while ($sw.ElapsedMilliseconds -lt $TimeoutMs) {
        Pump-Messages 80
        if (& $Condition) { return $true }
    }
    return $false
}

function Set-DataRootFixture($fixture) {
    # TODO(Product): adapt to the plugin's data-root injection.
    # Native WPF Manager-style plugins can call DataRootResolver.SetForTests via
    # reflection (see QuickLook.Plugin.PluginManager/Scripts/capture-screenshots.ps1);
    # WebView2 plugins should redirect cache/UserDataFolder into $FixtureRoot instead.
    throw 'Set-DataRootFixture is not implemented yet. Replace TODO(Product).'
}

function Save-PanelShot($panel, [string]$path) {
    $panel.UpdateLayout()
    [System.Windows.Threading.Dispatcher]::CurrentDispatcher.Invoke([Action]{}, [System.Windows.Threading.DispatcherPriority]::Background)
    $panel.UpdateLayout()
    if ($panel.ActualWidth -le 0 -or $panel.ActualHeight -le 0) { throw 'Panel has zero size.' }
    $dpi = 96 * $Scale
    $rtb = New-Object System.Windows.Media.Imaging.RenderTargetBitmap(
        [int]($Width * $Scale), [int]($Height * $Scale), $dpi, $dpi,
        [System.Windows.Media.PixelFormats]::Pbgra32)
    $rtb.Render($panel)
    $enc = New-Object System.Windows.Media.Imaging.PngBitmapEncoder
    $enc.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($rtb))
    $dir = Split-Path -Parent $path
    if ($dir -and -not (Test-Path -LiteralPath $dir)) { New-Item -ItemType Directory -Path $dir -Force | Out-Null }
    $fs = New-Object System.IO.FileStream($path, [System.IO.FileMode]::Create, [System.IO.FileAccess]::Write)
    try { $enc.Save($fs) } finally { $fs.Dispose() }
}

$fixture = Build-Fixture
Set-DataRootFixture $fixture
$pass = 0
$fail = 0
$fxTheme = if ($Theme -eq 'light') { [QuickLook.Common.Plugin.Themes]::Light } else { [QuickLook.Common.Plugin.Themes]::Dark }

try {
    foreach ($cultureName in $Locale) {
        $culture = [System.Globalization.CultureInfo]::GetCultureInfo($cultureName)
        [System.Threading.Thread]::CurrentThread.CurrentUICulture = $culture
        [System.Threading.Thread]::CurrentThread.CurrentCulture = $culture
        [QuickLook.Plugin.PluginManager.Services.Loc]::Reload()  # TODO(Product): replace with the plugin's Loc type

        $ctx = New-Object QuickLook.Common.Plugin.ContextObject
        $ctx.Theme = $fxTheme
        $plugin = New-Object $PluginType
        $plugin.Init()
        $plugin.Prepare($fixture.UserPluginPath, $ctx)
        $plugin.View($fixture.UserPluginPath, $ctx)
        $panel = $ctx.ViewerContent
        $panel.Width = $Width
        $panel.Height = $Height
        $panel.HorizontalAlignment = 'Left'
        $panel.VerticalAlignment = 'Top'

        $win = New-Object System.Windows.Window
        $win.Title = 'Screenshot Capture'
        $win.Width = 1600
        $win.Height = 1200
        $win.WindowStyle = 'None'
        $win.ShowInTaskbar = $false
        $win.ShowActivated = $false
        $win.Opacity = 0.01
        $win.Left = -32000
        $win.Top = -32000
        $win.Content = $panel
        $win.Show()
        Pump-Messages 250

        # TODO(Scenarios): wait for the real loaded state (scan, catalog, preview) before switching tabs.
        $tabs = $panel.FindName('Tabs')
        $suffix = Get-LocaleSuffix $cultureName
        foreach ($tab in $onlyTabs) {
            $outputName = "real-tab-$tab.$suffix.png"
            $outputPath = Join-Path $OutDir $outputName
            switch ($tab) {
                'installed' { $tabs.SelectedIndex = 0 }
                'catalog' { $tabs.SelectedIndex = 1 }
                'logs' { $tabs.SelectedIndex = 2 }
                'repair' { $tabs.SelectedIndex = 3 }
            }
            Pump-Messages 280
            Save-PanelShot $panel $outputPath
            Write-Host ("PASS  capture  " + $outputName) -ForegroundColor Green
            $pass++
        }

        $win.Close()
        $plugin.Cleanup()
        Pump-Messages 120
    }
} finally {
    if (-not $KeepFixture -and (Test-Path -LiteralPath $FixtureRoot)) {
        $publicRoot = [System.IO.Path]::GetFullPath((Join-Path $env:PUBLIC 'QuickLookScreenshots'))
        $full = [System.IO.Path]::GetFullPath($FixtureRoot)
        if ($full.StartsWith($publicRoot, [StringComparison]::OrdinalIgnoreCase)) {
            Remove-Item -LiteralPath $full -Recurse -Force -ErrorAction SilentlyContinue
        }
    }
}

Write-Host ''
Write-Host ("TOTAL pass={0} fail={1}" -f $pass, $fail)
if ($fail -gt 0) { exit 1 }
exit 0