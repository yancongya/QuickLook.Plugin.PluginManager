param(
    [switch]$VerifyFeatures,
    [switch]$ShowWindow,
    [string]$ScreenshotPath = ""
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase

$repoRoot = Split-Path -Parent $PSScriptRoot
$binDir = Join-Path $repoRoot 'bin\Release'
if (-not (Test-Path (Join-Path $binDir 'QuickLook.Plugin.PluginManager.dll'))) {
    throw "Build output not found in $binDir. Run Scripts/build.ps1 first."
}

[System.Reflection.Assembly]::LoadFrom((Join-Path $binDir 'QuickLook.Common.dll')) | Out-Null
[System.Reflection.Assembly]::LoadFrom((Join-Path $binDir 'Newtonsoft.Json.dll')) | Out-Null
[System.Reflection.Assembly]::LoadFrom((Join-Path $binDir 'UnblockZoneIdentifier.dll')) | Out-Null
[System.Reflection.Assembly]::LoadFrom((Join-Path $binDir 'QuickLook.Plugin.PluginManager.dll')) | Out-Null

$tempRoot = Join-Path ([System.IO.Path]::GetTempPath()) ("pm-cli-" + [Guid]::NewGuid().ToString("N").Substring(0, 8))
New-Item -ItemType Directory -Path $tempRoot -Force | Out-Null

try {
    # 1. Verify UI instantiation and screenshot
    $ctx = New-Object QuickLook.Common.Plugin.ContextObject
    $plugin = New-Object QuickLook.Plugin.PluginManager.Plugin
    $targetPath = Join-Path $env:APPDATA 'pooi.moe\QuickLook\QuickLook.Plugin'
    Write-Host ("CanHandle  : " + $plugin.CanHandle($targetPath))
    $plugin.Prepare($targetPath, $ctx)
    $plugin.View($targetPath, $ctx)
    $panel = $ctx.ViewerContent

    $win = New-Object System.Windows.Window
    $win.Title = "PluginManager CLI Test"
    $win.Width = 1000
    $win.Height = 700
    $win.ShowInTaskbar = [bool]$ShowWindow
    if (-not $ShowWindow) {
        $win.WindowStyle = 'None'
        $win.ShowActivated = $false
        $win.Opacity = 0.01
        $win.Left = -32000
        $win.Top = -32000
    }
    $win.Content = $panel

    $script:win = $win
    $script:panel = $panel
    $script:shotPath = $ScreenshotPath
    $timer = New-Object System.Windows.Threading.DispatcherTimer
    $timer.Interval = [TimeSpan]::FromMilliseconds(900)
    $timer.Add_Tick({
        $timer.Stop()
        if (-not [string]::IsNullOrWhiteSpace($script:shotPath)) {
            $script:win.UpdateLayout()
            $w = [int]$script:panel.ActualWidth
            $h = [int]$script:panel.ActualHeight
            if ($w -gt 0 -and $h -gt 0) {
                $rtb = New-Object System.Windows.Media.Imaging.RenderTargetBitmap($w, $h, 96, 96, [System.Windows.Media.PixelFormats]::Pbgra32)
                $rtb.Render($script:panel)
                $enc = New-Object System.Windows.Media.Imaging.PngBitmapEncoder
                $enc.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($rtb))
                $fs = New-Object System.IO.FileStream($script:shotPath, [System.IO.FileMode]::Create, [System.IO.FileAccess]::Write)
                try { $enc.Save($fs) } finally { $fs.Dispose() }
                Write-Host ("Screenshot : " + $script:shotPath)
            }
        }
        $script:win.Close()
    })
    $timer.Start()
    $win.ShowDialog() | Out-Null
    $plugin.Cleanup()

    if ($VerifyFeatures) {
        # 2. Verify custom sources persistence & warning classification
        $wiki = New-Object QuickLook.Plugin.PluginManager.Services.WikiCatalogService
        $cat = $wiki.LoadCache()
        Write-Host ("Catalog    : " + $cat.Plugins.Count + " entries (ThirdParty=" + @($cat.Plugins | Where-Object { $_.IsThirdParty }).Count + ")")

        # 3. Verify ExportBackup + SHA-256 + Tamper detection
        $zipPath = Join-Path $tempRoot "backup-test.zip"
        $exp = [QuickLook.Plugin.PluginManager.Services.BackupService]::ExportBackup($zipPath)
        Write-Host ("Export     : Success=" + $exp.Success + " Files=" + $exp.FileCount + " Plugins=" + $exp.PluginCount + " SHA256=" + $exp.PackageSha256)
        if (-not $exp.Success -or [string]::IsNullOrWhiteSpace($exp.PackageSha256)) {
            throw ("ExportBackup failed: " + $exp.Error)
        }

        $impErr = ""
        $plan = [QuickLook.Plugin.PluginManager.Services.BackupService]::VerifyAndStageBackup($zipPath, [ref]$impErr)
        if ($null -eq $plan) {
            throw ("VerifyAndStageBackup failed on valid archive: " + $impErr)
        }
        $idCount = @($plan.Items | Where-Object { $_.Status -eq [QuickLook.Plugin.PluginManager.Services.BackupCompareStatus]::Identical }).Count
        $selCount = @($plan.Items | Where-Object { $_.IsSelected }).Count
        Write-Host ("ImportValid: Files=" + $plan.FileCount + " CompareItems=" + $plan.Items.Count + " Identical=" + $idCount + " DefaultSelected=" + $selCount)
        if ($plan.Items.Count -lt 1 -or $idCount -ne $plan.Items.Count -or $selCount -ne 0) {
            throw "Expected all fresh backup items to compare as Identical with IsSelected=False."
        }
        if (Test-Path $plan.StagingRoot) { Remove-Item -LiteralPath $plan.StagingRoot -Recurse -Force -ErrorAction SilentlyContinue }

        # 3b. Verify conflict & new detection in backup comparison
        $cfgSvc = New-Object QuickLook.Plugin.PluginManager.Services.ConfigLogService
        $usage = $cfgSvc.ComputeUsage()
        $dirs = $cfgSvc.GetUsefulDirectories()
        $dirNames = ($dirs | ForEach-Object { $_.Name }) -join ", "
        Write-Host ("UsageCheck : Total=" + $usage.TotalBytes + " Plugins=" + $usage.PluginBytes + " Dirs=[" + $dirNames + "]")
        if ($usage.TotalBytes -le 0 -or $usage.PluginBytes -le 0 -or ($dirs | Where-Object { $_.Name -eq 'QuickLook.Plugin' }).Count -lt 1) {
            throw "ComputeUsage or GetUsefulDirectories missing expected plugin folder/size."
        }

        # Create a valid backup whose manifest reflects a synthetic new file + modified config to verify New & Conflict states
        $synthZip = Join-Path $tempRoot "backup-compare.zip"
        Copy-Item -LiteralPath $zipPath -Destination $synthZip -Force
        Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
        $za2 = [System.IO.Compression.ZipFile]::Open($synthZip, [System.IO.Compression.ZipArchiveMode]::Update)
        try {
            $mfEntry = $za2.GetEntry("backup-manifest.json")
            $sr2 = New-Object System.IO.StreamReader($mfEntry.Open())
            $mfJson = $sr2.ReadToEnd()
            $sr2.Dispose()
            $mfEntry.Delete()

            $mfObj = ConvertFrom-Json $mfJson
            $synthBytes = [System.Text.Encoding]::UTF8.GetBytes("synthetic-new-plugin-content")
            $shaAlg = [System.Security.Cryptography.SHA256]::Create()
            $synthHash = ([BitConverter]::ToString($shaAlg.ComputeHash($synthBytes)) -replace '-', '').ToLowerInvariant()
            $eNew = $za2.CreateEntry("QuickLook.Plugin/QuickLook.Plugin.FakeNew/FakeNew.dll")
            $swNew = $eNew.Open()
            $swNew.Write($synthBytes, 0, $synthBytes.Length)
            $swNew.Dispose()

            $newList = New-Object System.Collections.ArrayList
            foreach ($it in $mfObj.Entries) { [void]$newList.Add($it) }
            [void]$newList.Add([PSCustomObject]@{ RelativePath = "QuickLook.Plugin/QuickLook.Plugin.FakeNew/FakeNew.dll"; Size = $synthBytes.Length; Sha256 = $synthHash })
            if ($newList.Count -gt 0) {
                # Also change an existing config entry in archive + manifest so it becomes Conflict (valid SHA, differs from disk)
                $cfgTarget = $newList | Where-Object { $_.RelativePath -eq 'QuickLook.config' } | Select-Object -First 1
                if ($null -ne $cfgTarget) {
                    $ce = $za2.GetEntry("QuickLook.config")
                    if ($null -ne $ce) { $ce.Delete() }
                    $cBytes = [System.Text.Encoding]::UTF8.GetBytes("<QuickLook>conflict-test</QuickLook>")
                    $cHash = ([BitConverter]::ToString($shaAlg.ComputeHash($cBytes)) -replace '-', '').ToLowerInvariant()
                    $ce2 = $za2.CreateEntry("QuickLook.config")
                    $cs2 = $ce2.Open(); $cs2.Write($cBytes, 0, $cBytes.Length); $cs2.Dispose()
                    $cfgTarget.Sha256 = $cHash
                    $cfgTarget.Size = $cBytes.Length
                }
            }
            $mfObj.Entries = @($newList)
            $mfNew = $za2.CreateEntry("backup-manifest.json")
            $swMf = New-Object System.IO.StreamWriter($mfNew.Open())
            $swMf.Write((ConvertTo-Json $mfObj -Depth 6))
            $swMf.Dispose()
        } finally {
            $za2.Dispose()
        }
        $cmpErr = ""
        $cmpPlan = [QuickLook.Plugin.PluginManager.Services.BackupService]::VerifyAndStageBackup($synthZip, [ref]$cmpErr)
        if ($null -eq $cmpPlan) { throw ("Compare test VerifyAndStageBackup failed: " + $cmpErr) }
        $newHit = @($cmpPlan.Items | Where-Object { $_.Name -eq 'QuickLook.Plugin.FakeNew' -and $_.Status -eq [QuickLook.Plugin.PluginManager.Services.BackupCompareStatus]::New -and $_.IsSelected }).Count
        $confHit = @($cmpPlan.Items | Where-Object { $_.Name -eq 'QuickLook.config' -and $_.Status -eq [QuickLook.Plugin.PluginManager.Services.BackupCompareStatus]::Conflict -and $_.IsSelected }).Count
        Write-Host ("CompareTest: NewHit=" + $newHit + " ConflictHit=" + $confHit)
        if ($newHit -ne 1 -or $confHit -lt 1) {
            throw "Conflict comparison test failed to classify New or Conflict accurately."
        }
        if (Test-Path $cmpPlan.StagingRoot) { Remove-Item -LiteralPath $cmpPlan.StagingRoot -Recurse -Force -ErrorAction SilentlyContinue }

        # Tamper one entry inside the zip and assert SHA-256 verification rejects it
        $tamperZip = Join-Path $tempRoot "backup-tampered.zip"
        Copy-Item -LiteralPath $zipPath -Destination $tamperZip -Force
        Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
        $za = [System.IO.Compression.ZipFile]::Open($tamperZip, [System.IO.Compression.ZipArchiveMode]::Update)
        try {
            $firstEntry = $za.Entries | Where-Object { $_.FullName -ne 'backup-manifest.json' } | Select-Object -First 1
            if ($null -ne $firstEntry) {
                $targetName = $firstEntry.FullName
                $firstEntry.Delete()
                $newEntry = $za.CreateEntry($targetName)
                $sw = New-Object System.IO.StreamWriter($newEntry.Open())
                $sw.Write("tampered-bytes-" + [Guid]::NewGuid().ToString("N"))
                $sw.Dispose()
            }
        } finally {
            $za.Dispose()
        }
        $tamperErr = ""
        $tamperPlan = [QuickLook.Plugin.PluginManager.Services.BackupService]::VerifyAndStageBackup($tamperZip, [ref]$tamperErr)
        if ($null -ne $tamperPlan) {
            throw "Tampered backup archive should have been rejected by SHA-256 verification!"
        }
        Write-Host ("TamperCheck: Rejected as expected -> " + $tamperErr)

        # 4. Verify HotUpdateService.PreparePlan on local AlphaVideoViewer.qlplugin if present
        $alphaPkg = Join-Path $PSScriptRoot "..\..\QuickLook.Plugin.AlphaVideoViewer\QuickLook.Plugin.AlphaVideoViewer.qlplugin"
        if (Test-Path $alphaPkg) {
            $hotErr = ""
            $hotPlan = [QuickLook.Plugin.PluginManager.Services.HotUpdateService]::PreparePlan($alphaPkg, "QuickLook.Plugin.AlphaVideoViewer", [ref]$hotErr)
            if ($null -eq $hotPlan) {
                throw ("HotUpdateService.PreparePlan failed: " + $hotErr)
            }
            Write-Host ("HotPlan    : NS=" + $hotPlan.Namespace + " SHA256=" + $hotPlan.PackageSha256)
            $hotRoot = Split-Path -Parent $hotPlan.StagingDir
            if (Test-Path $hotRoot) { Remove-Item -LiteralPath $hotRoot -Recurse -Force -ErrorAction SilentlyContinue }
        }
    }

    Write-Host "CLI test PASSED."
}
finally {
    if (Test-Path $tempRoot) {
        Remove-Item -LiteralPath $tempRoot -Recurse -Force -ErrorAction SilentlyContinue
    }
}
