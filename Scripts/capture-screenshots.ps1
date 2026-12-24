<#
.SYNOPSIS
  Deterministic real-WPF-panel screenshots for README and landing pages.

.DESCRIPTION
  Loads the Release build of QuickLook.Plugin.PluginManager, mounts the real
  PluginManagerPanel off-screen at a fixed viewport, feeds it a clean fixture
  data root, and renders one PNG per tab/locale. No live QuickLook process,
  user profile data, network access, or desktop capture is used.

  Default output names (docs/assets):
    real-tab-installed.zh.png  real-tab-installed.en.png
    real-tab-catalog.zh.png    real-tab-catalog.en.png
    real-tab-logs.zh.png       real-tab-logs.en.png
    real-tab-repair.zh.png     real-tab-repair.en.png

.PARAMETER Check
  Do not capture. Verify the expected PNG files exist, have the expected pixel
  size, are non-blank, and that README/landing references use the localized
  assets instead of stale unlocalized names.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File Scripts\capture-screenshots.ps1

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File Scripts\capture-screenshots.ps1 -Check

.NOTES
  Exit code 0 = success, 1 = failure. Requires a prior Release build.
#>
param(
    [ValidateSet('readme')]
    [string]$Preset = 'readme',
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
elseif (-not [System.IO.Path]::IsPathRooted($OutDir)) { $OutDir = Join-Path $repoRoot $OutDir }
if ([string]::IsNullOrWhiteSpace($FixtureRoot)) {
    $FixtureRoot = Join-Path (Join-Path $env:PUBLIC 'QuickLookScreenshots') 'PluginManager'
}
elseif (-not [System.IO.Path]::IsPathRooted($FixtureRoot)) {
    $FixtureRoot = Join-Path $repoRoot $FixtureRoot
}

$tabs = @('installed', 'catalog', 'logs', 'repair')
$Locale = @($Locale | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim() } | Where-Object { $_ })
foreach ($cultureName in $Locale) {
    if ($cultureName -notin @('zh-CN', 'en-US')) { throw "Unknown locale '$cultureName'. Valid values: zh-CN, en-US" }
}
$onlyTabs = @($Only | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim().ToLowerInvariant() } | Where-Object { $_ })
foreach ($name in $onlyTabs) {
    if ($tabs -notcontains $name) { throw "Unknown tab '$name'. Valid values: $($tabs -join ', ')" }
}

function Get-LocaleSuffix([string]$cultureName) {
    if ($cultureName -like 'zh*') { return 'zh' }
    return 'en'
}

function Get-ExpectedShotPaths {
    $list = @()
    foreach ($cultureName in $Locale) {
        $suffix = Get-LocaleSuffix $cultureName
        foreach ($name in $onlyTabs) {
            $file = "real-tab-$name.$suffix.png"
            $list += [pscustomobject]@{
                Tab = $name
                Culture = $cultureName
                Suffix = $suffix
                FileName = $file
                Path = (Join-Path $OutDir $file)
            }
        }
    }
    return $list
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
    $expected = Get-ExpectedShotPaths
    $expectedWidth = [int]($Width * $Scale)
    $expectedHeight = [int]($Height * $Scale)

    foreach ($shot in $expected) {
        if (-not (Test-Path -LiteralPath $shot.Path)) {
            Write-Host ("FAIL  missing  " + $shot.FileName) -ForegroundColor Red
            $fail++
            continue
        }
        $img = [System.Drawing.Image]::FromFile($shot.Path)
        try {
            $w = $img.Width
            $h = $img.Height
        } finally {
            $img.Dispose()
        }
        if ($w -ne $expectedWidth -or $h -ne $expectedHeight) {
            Write-Host ("FAIL  size     {0} = {1}x{2}, expected {3}x{4}" -f $shot.FileName, $w, $h, $expectedWidth, $expectedHeight) -ForegroundColor Red
            $fail++
        } elseif (-not (Test-ImageNonBlank $shot.Path)) {
            Write-Host ("FAIL  blank    " + $shot.FileName) -ForegroundColor Red
            $fail++
        } else {
            Write-Host ("PASS  image    {0} ({1}x{2})" -f $shot.FileName, $w, $h) -ForegroundColor Green
            $pass++
        }
    }

    $readmeEn = Join-Path $repoRoot 'README.md'
    $readmeZh = Join-Path $repoRoot 'README.zh-CN.md'
    $indexHtml = Join-Path $repoRoot 'docs\index.html'
    $managerJs = Join-Path $repoRoot 'docs\manager.js'

    $refs = @()
    if ($Locale -contains 'en-US') {
        foreach ($name in $onlyTabs) {
            if (Test-Path -LiteralPath $readmeEn) {
                $text = [System.IO.File]::ReadAllText($readmeEn)
                $needle = "docs/assets/real-tab-$name.en.png"
                $refs += [pscustomobject]@{ Name = "README.md -> $needle"; Ok = ($text -match ([regex]::Escape($needle) + '(?:\?v=[^)\s]+)?')) }
            }
        }
    }
    if ($Locale -contains 'zh-CN') {
        foreach ($name in $onlyTabs) {
            if (Test-Path -LiteralPath $readmeZh) {
                $text = [System.IO.File]::ReadAllText($readmeZh)
                $needle = "docs/assets/real-tab-$name.zh.png"
                $refs += [pscustomobject]@{ Name = "README.zh-CN.md -> $needle"; Ok = ($text -match ([regex]::Escape($needle) + '(?:\?v=[^)\s]+)?')) }
            }
        }
    }
    foreach ($file in @($readmeEn, $readmeZh, $indexHtml, $managerJs)) {
        if (-not (Test-Path -LiteralPath $file)) { continue }
        $text = [System.IO.File]::ReadAllText($file)
        foreach ($name in $tabs) {
            $stale = "real-tab-$name.png"
            if ($text.Contains($stale)) {
                $refs += [pscustomobject]@{ Name = "$(Split-Path -Leaf $file) -> stale $stale"; Ok = $false }
            }
        }
    }
    if (Test-Path -LiteralPath $indexHtml) {
        $text = [System.IO.File]::ReadAllText($indexHtml)
        $refs += [pscustomobject]@{ Name = 'docs/index.html -> localized initial shot'; Ok = ($text -match 'real-tab-installed\.(zh|en)\.png') }
    }
    if (Test-Path -LiteralPath $managerJs) {
        $text = [System.IO.File]::ReadAllText($managerJs)
        $refs += [pscustomobject]@{ Name = 'docs/manager.js -> localized shot template'; Ok = ($text -match 'real-tab-\$\{key\}\.\$\{.*\}\.png|real-tab-\$\{.*\}\.\$\{.*\}\.png|real-tab-.*\.(zh|en)\.png') }
    }

    foreach ($ref in $refs) {
        if ($ref.Ok) {
            Write-Host ("PASS  ref      " + $ref.Name) -ForegroundColor Green
            $pass++
        } else {
            Write-Host ("FAIL  ref      " + $ref.Name) -ForegroundColor Red
            $fail++
        }
    }

    Write-Host ''
    Write-Host ("TOTAL pass={0} fail={1}" -f $pass, $fail)
    if ($fail -gt 0) { exit 1 }
    exit 0
}

if ($Check) { Invoke-Check }

if (-not (Test-Path -LiteralPath (Join-Path $binDir 'QuickLook.Plugin.PluginManager.dll'))) {
    throw "Build output not found in $binDir. Run Scripts\build.ps1 first."
}

[System.Reflection.Assembly]::LoadFrom((Join-Path $binDir 'QuickLook.Common.dll')) | Out-Null
[System.Reflection.Assembly]::LoadFrom((Join-Path $binDir 'Newtonsoft.Json.dll')) | Out-Null
[System.Reflection.Assembly]::LoadFrom((Join-Path $binDir 'UnblockZoneIdentifier.dll')) | Out-Null
[System.Reflection.Assembly]::LoadFrom((Join-Path $binDir 'QuickLook.Plugin.PluginManager.dll')) | Out-Null

$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
function Write-Utf8([string]$path, [string]$text) {
    $dir = Split-Path -Parent $path
    if ($dir -and -not (Test-Path -LiteralPath $dir)) { New-Item -ItemType Directory -Path $dir -Force | Out-Null }
    [System.IO.File]::WriteAllText($path, $text, $utf8NoBom)
}

function New-FixtureDll([string]$path, [string]$version) {
    $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    if (-not (Test-Path -LiteralPath $csc)) {
        $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
    }
    if (-not (Test-Path -LiteralPath $csc)) { throw 'csc.exe (.NET Framework compiler) not found; cannot create fixture assemblies.' }
    $src = [System.IO.Path]::ChangeExtension($path, '.fixture.cs')
    $code = @"
using System.Reflection;
[assembly: AssemblyTitle("QuickLook screenshot fixture")]
[assembly: AssemblyFileVersion("$version")]
[assembly: AssemblyVersion("$version")]
public static class ScreenshotFixtureMarker { }
"@
    [System.IO.File]::WriteAllText($src, $code, [System.Text.Encoding]::ASCII)
    & $csc /nologo /target:library /out:$path $src | Out-Null
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $path)) { throw "Failed to compile fixture assembly: $path" }
    Remove-Item -LiteralPath $src -Force -ErrorAction SilentlyContinue
}

function Build-Fixture {
    $publicRoot = [System.IO.Path]::GetFullPath((Join-Path $env:PUBLIC 'QuickLookScreenshots'))
    $full = [System.IO.Path]::GetFullPath($FixtureRoot)
    if (-not $full.StartsWith($publicRoot, [StringComparison]::OrdinalIgnoreCase)) {
        throw "FixtureRoot must be inside $publicRoot (got $full)."
    }
    if (Test-Path -LiteralPath $full) { Remove-Item -LiteralPath $full -Recurse -Force }

    $dataRoot = Join-Path $full 'Data'
    $pluginRoot = Join-Path $dataRoot 'QuickLook.Plugin'
    $managerRoot = Join-Path $dataRoot 'PluginManager'
    $appRoot = Join-Path $full 'QuickLook'
    $appPluginRoot = Join-Path $appRoot 'QuickLook.Plugin'
    foreach ($dir in @($dataRoot, $pluginRoot, $managerRoot, $appRoot, $appPluginRoot)) {
        New-Item -ItemType Directory -Path $dir -Force | Out-Null
    }

    $plugins = @(
        @{ Folder = 'QuickLook.Plugin.PluginManager'; Version = '1.3.0.0'; Description = 'Manage installed QuickLook plugins, discover new ones, and repair plugin data. 管理已安装插件、发现新插件并修复插件数据。' },
        @{ Folder = 'QuickLook.Plugin.PagViewer'; Version = '1.0.0.0'; Description = 'Preview PAG (Portable Animated Graphics) animated files. 预览 PAG 动画文件。' },
        @{ Folder = 'QuickLook.Plugin.SvgaViewer'; Version = '1.0.0.0'; Description = 'Preview SVGA animation files (1.x + 2.x). 预览 SVGA 动画文件（支持 1.x 和 2.x）。' },
        @{ Folder = 'QuickLook.Plugin.AlphaVideoViewer'; Version = '1.0.0.0'; Description = 'Preview live-stream gift/effect transparent videos with true transparency. 预览直播礼物/特效透明视频。' }
    )
    foreach ($p in $plugins) {
        $dir = Join-Path $pluginRoot $p.Folder
        New-Item -ItemType Directory -Path $dir -Force | Out-Null
        $meta = @"
<?xml version="1.0" encoding="utf-8"?>
<Metadata>
  <Namespace>$($p.Folder)</Namespace>
  <Version>1</Version>
  <Description>$($p.Description)</Description>
</Metadata>
"@
        Write-Utf8 (Join-Path $dir 'QuickLook.Plugin.Metadata.config') $meta
        New-FixtureDll (Join-Path $dir ($p.Folder + '.dll')) $p.Version
    }

    $builtIns = @(
        @{ Folder = 'QuickLook.Plugin.HelixViewer'; Version = '1.0.1.0'; Description = 'Preview 3D models. 预览 3D 模型。' },
        @{ Folder = 'QuickLook.Plugin.OfficeViewer'; Version = '4.0.0.0'; Description = 'Preview Word, Excel, and PowerPoint files without Office installed. 无需安装 Office 即可预览文档。' }
    )
    foreach ($p in $builtIns) {
        $dir = Join-Path $appPluginRoot $p.Folder
        New-Item -ItemType Directory -Path $dir -Force | Out-Null
        $meta = @"
<?xml version="1.0" encoding="utf-8"?>
<Metadata>
  <Namespace>$($p.Folder)</Namespace>
  <Version>1</Version>
  <Description>$($p.Description)</Description>
</Metadata>
"@
        Write-Utf8 (Join-Path $dir 'QuickLook.Plugin.Metadata.config') $meta
        New-FixtureDll (Join-Path $dir ($p.Folder + '.dll')) $p.Version
    }

    $mainConfig = @"
<?xml version="1.0" encoding="utf-8"?>
<Settings>
  <ShowTrayIcon>True</ShowTrayIcon>
  <UseTransparency>True</UseTransparency>
  <WindowBackdrop>Acrylic10</WindowBackdrop>
  <Topmost>False</Topmost>
  <ShowInTaskbar>False</ShowInTaskbar>
  <AutoCloseHolding>True</AutoCloseHolding>
</Settings>
"@
    Write-Utf8 (Join-Path $dataRoot 'QuickLook.config') $mainConfig
    Write-Utf8 (Join-Path $dataRoot 'QuickLook.Plugin.PagViewer.config') @"
<?xml version="1.0" encoding="utf-8"?>
<Settings>
  <VolumeDouble>1</VolumeDouble>
  <ShouldLoop>True</ShouldLoop>
</Settings>
"@
    Write-Utf8 (Join-Path $dataRoot 'QuickLook.Plugin.SvgaViewer.config') @"
<?xml version="1.0" encoding="utf-8"?>
<Settings>
  <ShouldLoop>True</ShouldLoop>
</Settings>
"@
    Write-Utf8 (Join-Path $dataRoot 'QuickLook.Exception.log') @"
2026-12-20 09:12:03.114 [Info] QuickLook started
2026-12-20 09:12:03.531 [Info] PluginManager loaded
"@
    Write-Utf8 (Join-Path $managerRoot 'manager.log') @"
2026-12-20 09:15:10 [Info] Catalog cache refreshed
2026-12-20 09:15:10 [Info] Ready
"@
    Write-Utf8 (Join-Path $managerRoot 'custom-sources.json') '[]'

    $catalog = @{
        SchemaVersion = 1
        SourceUrl = 'https://raw.githubusercontent.com/wiki/QL-Win/QuickLook/Available-Plugins.md'
        ETag = ''
        UpdatedAt = '2026-12-20T09:15:10Z'
        Plugins = @(
            @{ Name = 'QuickLook.Plugin.TextViewer'; VersionText = '4.5.0'; Description = 'Preview text files with encoding detection. 预览文本并检测编码。'; RepoUrl = 'https://github.com/QL-Win/QuickLook'; ReleasesUrl = 'https://github.com/QL-Win/QuickLook/releases'; IsLegacy = $false; ListName = '' },
            @{ Name = 'QuickLook.Plugin.ImageViewer'; VersionText = '4.5.0'; Description = 'Preview common image formats. 预览常见图片格式。'; RepoUrl = 'https://github.com/QL-Win/QuickLook'; ReleasesUrl = 'https://github.com/QL-Win/QuickLook/releases'; IsLegacy = $false; ListName = '' },
            @{ Name = 'QuickLook.Plugin.PagViewer'; VersionText = '1.0.0'; Description = 'Preview PAG (Portable Animated Graphics) animated files. 预览 PAG 动画文件。'; RepoUrl = 'https://github.com/yancongya/QuickLook.Plugin.PagViewer'; ReleasesUrl = 'https://github.com/yancongya/QuickLook.Plugin.PagViewer/releases'; IsLegacy = $false; ListName = '' },
            @{ Name = 'QuickLook.Plugin.SvgaViewer'; VersionText = '1.0.0'; Description = 'Preview SVGA animation files (1.x + 2.x). 预览 SVGA 动画文件。'; RepoUrl = 'https://github.com/yancongya/QuickLook.Plugin.SvgaViewer'; ReleasesUrl = 'https://github.com/yancongya/QuickLook.Plugin.SvgaViewer/releases'; IsLegacy = $false; ListName = '' },
            @{ Name = 'QuickLook.Plugin.AlphaVideoViewer'; VersionText = '1.0.0'; Description = 'Preview live-stream gift/effect transparent videos. 预览透明特效视频。'; RepoUrl = 'https://github.com/yancongya/QuickLook.Plugin.AlphaVideoViewer'; ReleasesUrl = 'https://github.com/yancongya/QuickLook.Plugin.AlphaVideoViewer/releases'; IsLegacy = $false; ListName = '' },
            @{ Name = 'QuickLook.Plugin.PluginManager'; VersionText = '1.3.0'; Description = 'Manage installed QuickLook plugins and repair plugin data. 管理已安装插件并修复插件数据。'; RepoUrl = 'https://github.com/yancongya/QuickLook.Plugin.PluginManager'; ReleasesUrl = 'https://github.com/yancongya/QuickLook.Plugin.PluginManager/releases'; IsLegacy = $false; ListName = '' }
        )
    } | ConvertTo-Json -Depth 6
    Write-Utf8 (Join-Path $managerRoot 'catalog.json') $catalog

    return [pscustomobject]@{
        DataRoot = $dataRoot
        UserPluginPath = $pluginRoot
        AppRoot = $appRoot
        MainConfig = (Join-Path $dataRoot 'QuickLook.config')
    }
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
    $info = New-Object QuickLook.Plugin.PluginManager.Services.DataRootInfo
    $info.Success = $true
    $info.DataRoot = $fixture.DataRoot
    $info.CanonicalDataRoot = $fixture.DataRoot
    $info.UserPluginPath = $fixture.UserPluginPath
    $info.AppPath = $fixture.AppRoot
    $info.Source = 'capture-fixture'
    $method = [QuickLook.Plugin.PluginManager.Services.DataRootResolver].GetMethod(
        'SetForTests',
        [System.Reflection.BindingFlags]'Static,NonPublic')
    if ($null -eq $method) { throw 'DataRootResolver.SetForTests not found.' }
    $method.Invoke($null, [object[]]@($info.PSObject.BaseObject)) | Out-Null
}

function Save-PanelShot($panel, [string]$path) {
    $panel.UpdateLayout()
    [System.Windows.Threading.Dispatcher]::CurrentDispatcher.Invoke(
        [Action]{}, [System.Windows.Threading.DispatcherPriority]::Background)
    $panel.UpdateLayout()
    if ($panel.ActualWidth -le 0 -or $panel.ActualHeight -le 0) { throw 'Panel has zero size.' }
    $dpi = 96 * $Scale
    $pixelW = [int]($Width * $Scale)
    $pixelH = [int]($Height * $Scale)
    $rtb = New-Object System.Windows.Media.Imaging.RenderTargetBitmap(
        $pixelW, $pixelH, $dpi, $dpi,
        [System.Windows.Media.PixelFormats]::Pbgra32)
    $rtb.Render($panel)
    $enc = New-Object System.Windows.Media.Imaging.PngBitmapEncoder
    $enc.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($rtb))
    $dir = Split-Path -Parent $path
    if ($dir -and -not (Test-Path -LiteralPath $dir)) { New-Item -ItemType Directory -Path $dir -Force | Out-Null }
    $fs = New-Object System.IO.FileStream($path, [System.IO.FileMode]::Create, [System.IO.FileAccess]::Write)
    try { $enc.Save($fs) } finally { $fs.Dispose() }
}

if (Test-Path -LiteralPath $OutDir) {
    Write-Host ("Output dir : " + $OutDir)
} else {
    New-Item -ItemType Directory -Path $OutDir -Force | Out-Null
}

$fixture = Build-Fixture
Write-Host ("Fixture    : " + $fixture.DataRoot)
Set-DataRootFixture $fixture

$pass = 0
$fail = 0
$fxTheme = if ($Theme -eq 'light') { [QuickLook.Common.Plugin.Themes]::Light } else { [QuickLook.Common.Plugin.Themes]::Dark }

try {
    foreach ($cultureName in $Locale) {
        $culture = [System.Globalization.CultureInfo]::GetCultureInfo($cultureName)
        [System.Threading.Thread]::CurrentThread.CurrentUICulture = $culture
        [System.Threading.Thread]::CurrentThread.CurrentCulture = $culture
        [QuickLook.Plugin.PluginManager.Services.Loc]::Reload()

        $ctx = New-Object QuickLook.Common.Plugin.ContextObject
        $ctx.Theme = $fxTheme
        $plugin = New-Object QuickLook.Plugin.PluginManager.Plugin
        $plugin.Init()
        $plugin.Prepare($fixture.UserPluginPath, $ctx)
        $plugin.View($fixture.UserPluginPath, $ctx)
        $panel = $ctx.ViewerContent
        if ($null -eq $panel) { throw 'Plugin.View did not create a panel.' }

        $panel.Width = $Width
        $panel.Height = $Height
        $panel.HorizontalAlignment = 'Left'
        $panel.VerticalAlignment = 'Top'

        $win = New-Object System.Windows.Window
        $win.Title = 'PluginManager Screenshot Capture'
        $win.Width = 1600
        $win.Height = 1200
        $win.WindowStyle = 'None'
        $win.ShowInTaskbar = $false
        $win.ShowActivated = $false
        $win.Opacity = 0.01
        $win.Left = -32000
        $win.Top = -32000
        $win.Content = $panel
        $script:captureWindow = $win
        $win.Show()
        Pump-Messages 250

        $list = $panel.FindName('InstalledList')
        $scanned = Wait-Until {
            if ($null -eq $list) { return $false }
            return ($list.Items.Count -ge 6)
        } 12000
        if (-not $scanned) { throw 'Installed plugin scan did not finish within 12s.' }
        Pump-Messages 250

        $tabsControl = $panel.FindName('Tabs')
        $availList = $panel.FindName('AvailableList')
        if ($null -eq $tabsControl) { throw 'Tabs control not found.' }

        $suffix = Get-LocaleSuffix $cultureName
        foreach ($tab in $onlyTabs) {
            $outputName = "real-tab-$tab.$suffix.png"
            $outputPath = Join-Path $OutDir $outputName
            try {
                switch ($tab) {
                    'installed' { $tabsControl.SelectedIndex = 0 }
                    'catalog' {
                        $tabsControl.SelectedIndex = 1
                        Pump-Messages 200
                        if ($null -ne $availList -and $availList.Items.Count -lt 4) {
                            Pump-Messages 400
                        }
                    }
                    'logs' {
                        $tabsControl.SelectedIndex = 2
                        Pump-Messages 250
                        $m = $panel.GetType().GetMethod('ShowConfigPath', [System.Reflection.BindingFlags]'Instance,NonPublic')
                        if ($null -eq $m) { throw 'ShowConfigPath not found.' }
                        $m.Invoke($panel, [object[]]@([string]$fixture.MainConfig)) | Out-Null
                    }
                    'repair' { $tabsControl.SelectedIndex = 3 }
                }
                $panel.UpdateLayout()
                Pump-Messages 280
                $panel.UpdateLayout()
                Save-PanelShot $panel $outputPath
                Write-Host ("PASS  capture  {0} ({1}x{2})" -f $outputName, [int]($Width * $Scale), [int]($Height * $Scale)) -ForegroundColor Green
                $pass++
            } catch {
                Write-Host ("FAIL  capture  {0}: {1}" -f $outputName, $_) -ForegroundColor Red
                $fail++
            }
        }

        $win.Close()
        $plugin.Cleanup()
        $win = $null
        Pump-Messages 120
    }
} finally {
    try { [QuickLook.Plugin.PluginManager.Services.DataRootResolver]::ResetForTests() } catch { }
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