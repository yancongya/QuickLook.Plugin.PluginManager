<#
.SYNOPSIS
  One-shot Windows QuickLook host smoke test for PluginManager data-root resolution.

.DESCRIPTION
  Drives the real installed QuickLook through its own named-pipe protocol
  (QuickLook.App.Pipe.<SID>, same channel the global Space hotkey uses):
      Toggle|<path>  -> ViewWindowManager.TogglePreview(path)
      Close          -> ViewWindowManager.ClosePreview()

  Cases:
    1. normal-file      <DataRoot>\QuickLook.config
    2. normal-folder    <DataRoot>\QuickLook.Plugin
    3. junction-folder  %TEMP%\ql-host-test\junc
    4. junction-file    %TEMP%\ql-host-test\junc\QuickLook.config   (issue #1 scenario)
    5. subst-folder     <free drive>:\QuickLook.Plugin
    6. negative-txt     a .txt outside the data root must NOT open the manager panel

  No keyboard input, focus change or Explorer window is needed. A QuickLook preview
  window will pop up briefly for each case and a screenshot of it is saved.

  Requirements: QuickLook running, PluginManager installed under DataRoot.

.NOTES
  Exit code 0 = no failures, 1 = at least one failure.
#>
param(
    [string]$DataRoot = (Join-Path $env:APPDATA 'pooi.moe\QuickLook'),
    [string]$ScreenshotDir = (Join-Path $env:TEMP 'ql-host-test-shots'),
    [switch]$SkipSubst,
    [switch]$SkipNegative
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$csharp = @"
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

public static class QlHostWin
{
    public delegate bool EnumProc(IntPtr hWnd, IntPtr lParam);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr lParam);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr hWnd, StringBuilder sb, int max);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hWnd, out RECT r);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern uint GetLongPathName(string shortPath, StringBuilder longPath, uint size);
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }

    public static string LongPath(string path)
    {
        try
        {
            var sb = new StringBuilder(1024);
            uint n = GetLongPathName(path, sb, (uint)sb.Capacity);
            if (n > 0) return sb.ToString();
        }
        catch { }
        return path;
    }

    public static string Title(IntPtr h)
    {
        var sb = new StringBuilder(512);
        GetWindowText(h, sb, 512);
        return sb.ToString();
    }

    public static string[] VisibleTitles(uint pid)
    {
        var list = new List<string>();
        EnumWindows((h, l) =>
        {
            uint p; GetWindowThreadProcessId(h, out p);
            if (p == pid && IsWindowVisible(h)) list.Add(Title(h));
            return true;
        }, IntPtr.Zero);
        return list.ToArray();
    }

    public static IntPtr FindVisibleByTitle(uint pid, string keyA, string keyB)
    {
        IntPtr found = IntPtr.Zero;
        EnumWindows((h, l) =>
        {
            uint p; GetWindowThreadProcessId(h, out p);
            if (p != pid || !IsWindowVisible(h)) return true;
            string t = Title(h);
            if (t.IndexOf(keyA, StringComparison.OrdinalIgnoreCase) >= 0 ||
                (!string.IsNullOrEmpty(keyB) && t.IndexOf(keyB, StringComparison.OrdinalIgnoreCase) >= 0))
            {
                found = h;
                return false;
            }
            return true;
        }, IntPtr.Zero);
        return found;
    }

    public static IntPtr FindVisiblePrefixed(uint pid, string prefix)
    {
        IntPtr found = IntPtr.Zero;
        EnumWindows((h, l) =>
        {
            uint p; GetWindowThreadProcessId(h, out p);
            if (p != pid || !IsWindowVisible(h)) return true;
            string t = Title(h);
            if (t.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                found = h;
                return false;
            }
            return true;
        }, IntPtr.Zero);
        return found;
    }

    public static int[] Rect(IntPtr h)
    {
        RECT r;
        GetWindowRect(h, out r);
        return new int[] { r.L, r.T, r.R, r.B };
    }
}
"@
if (-not ('QlHostWin' -as [type])) { Add-Type -TypeDefinition $csharp }

$script:results = @()
$sid = [System.Security.Principal.WindowsIdentity]::GetCurrent().User.Value
$pipeName = "QuickLook.App.Pipe.$sid"

function Add-Result([string]$name, [string]$status, [string]$detail) {
    $color = 'Gray'
    if ($status -eq 'PASS') { $color = 'Green' }
    elseif ($status -eq 'FAIL') { $color = 'Red' }
    elseif ($status -eq 'SKIP') { $color = 'Yellow' }
    Write-Host ("{0,-5} {1,-15} {2}" -f $status, $name, $detail) -ForegroundColor $color
    $script:results += [pscustomobject]@{ Name = $name; Status = $status; Detail = $detail }
}

function Get-QlPid {
    $p = Get-Process QuickLook -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $p) { throw 'QuickLook is not running. Start QuickLook from the tray first.' }
    return [uint32]$p.Id
}

function Send-QuickLookMessage([string]$message, [string]$path = '', [string]$options = '') {
    $client = New-Object System.IO.Pipes.NamedPipeClientStream('.', $pipeName, [System.IO.Pipes.PipeDirection]::Out)
    try {
        $client.Connect(3000)
        # UTF8 without BOM: a BOM would prefix the first message and QuickLook would ignore it
        $writer = New-Object System.IO.StreamWriter($client, (New-Object System.Text.UTF8Encoding($false)))
        try { $writer.WriteLine("$message|$path|$options"); $writer.Flush() } finally { $writer.Dispose() }
    } finally { $client.Dispose() }
}

function Save-WindowShot([IntPtr]$hwnd, [string]$path) {
    $r = [QlHostWin]::Rect($hwnd)
    $w = $r[2] - $r[0]
    $h = $r[3] - $r[1]
    if ($w -le 0 -or $h -le 0) { return $false }
    $dir = Split-Path -Parent $path
    if ($dir -and -not (Test-Path $dir)) { New-Item -ItemType Directory -Path $dir -Force | Out-Null }
    $bmp = New-Object System.Drawing.Bitmap $w, $h
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    try {
        $g.CopyFromScreen($r[0], $r[1], 0, 0, (New-Object System.Drawing.Size $w, $h))
        $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
        return $true
    } finally { $g.Dispose(); $bmp.Dispose() }
}

function Close-QuickLookPreview {
    for ($i = 0; $i -lt 3; $i++) {
        $qlPid = Get-QlPid
        if ([QlHostWin]::VisibleTitles($qlPid).Length -eq 0) { return $true }
        Send-QuickLookMessage 'QuickLook.App.PipeMessages.Close'
        Start-Sleep -Milliseconds 400
    }
    return ([QlHostWin]::VisibleTitles((Get-QlPid)).Length -eq 0)
}

function Invoke-PreviewCase {
    param(
        [string]$Name,
        [string]$Path,
        [string]$Expect = 'manager'   # 'manager' | 'not-manager'
    )
    $qlPid = Get-QlPid
    try {
        Close-QuickLookPreview | Out-Null
        Send-QuickLookMessage 'QuickLook.App.PipeMessages.Toggle' $Path ''

        if ($Expect -eq 'manager') {
            $target = [IntPtr]::Zero
            $sw = [System.Diagnostics.Stopwatch]::StartNew()
            while ($sw.ElapsedMilliseconds -lt 6000) {
                $target = [QlHostWin]::FindVisibleByTitle($qlPid, '插件管理', 'Plugin Manager')
                if ($target -ne [IntPtr]::Zero) { break }
                Start-Sleep -Milliseconds 150
            }
            if ($target -eq [IntPtr]::Zero) {
                $titles = [QlHostWin]::VisibleTitles($qlPid) -join ' | '
                throw "Manager preview did not appear within 6s. Visible QuickLook windows: [$titles]"
            }
            Start-Sleep -Milliseconds 800
            $title = [QlHostWin]::Title($target)
            $shot = Join-Path $ScreenshotDir ($Name + '.png')
            $saved = Save-WindowShot $target $shot
            $closed = Close-QuickLookPreview
            $detail = "title='$title'"
            if ($saved) { $detail += "; screenshot=$shot" }
            if (-not $closed) { $detail += '; WARN preview did not close' }
            Add-Result $Name 'PASS' $detail
        }
        else {
            $target = [IntPtr]::Zero
            $sw = [System.Diagnostics.Stopwatch]::StartNew()
            while ($sw.ElapsedMilliseconds -lt 4000) {
                $target = [QlHostWin]::FindVisiblePrefixed($qlPid, 'QuickLook - ')
                if ($target -ne [IntPtr]::Zero) { break }
                Start-Sleep -Milliseconds 150
            }
            $title = if ($target -ne [IntPtr]::Zero) { [QlHostWin]::Title($target) } else { '' }
            Close-QuickLookPreview | Out-Null
            if ($title -match '插件管理|Plugin Manager') {
                throw "Control file opened the manager panel unexpectedly: $title"
            }
            if ($title) { Add-Result $Name 'PASS' "title='$title' (not the manager panel)" }
            else { Add-Result $Name 'PASS' 'no preview window (not handled by the manager)' }
        }
    }
    catch {
        Add-Result $Name 'FAIL' $_.Exception.Message
        try { Close-QuickLookPreview | Out-Null } catch { }
    }
}

$testRoot = Join-Path $env:TEMP 'ql-host-test'
$junc = Join-Path $testRoot 'junc'
$substDrive = $null

try {
    $DataRoot = ([QlHostWin]::LongPath($DataRoot)).TrimEnd('\')
    $pluginDll = Join-Path $DataRoot 'QuickLook.Plugin\QuickLook.Plugin.PluginManager\QuickLook.Plugin.PluginManager.dll'
    if (-not (Test-Path $pluginDll)) { throw "PluginManager not installed under $DataRoot" }
    $null = Get-QlPid

    if (Test-Path $junc) { cmd /c rmdir "$junc" | Out-Null }
    if (Test-Path $testRoot) { Remove-Item -LiteralPath $testRoot -Recurse -Force }
    New-Item -ItemType Directory -Path $testRoot -Force | Out-Null
    $testRoot = ([QlHostWin]::LongPath($testRoot)).TrimEnd('\')
    $junc = Join-Path $testRoot 'junc'

    $hasJunc = $false
    cmd /c mklink /J "$junc" "$DataRoot" | Out-Null
    if ($LASTEXITCODE -eq 0 -and (Test-Path $junc)) { $hasJunc = $true }

    if (-not $SkipSubst) {
        $used = @()
        try { $used = subst | ForEach-Object { $_.Substring(0, 1).ToUpperInvariant() } } catch { }
        foreach ($l in @('Z','Y','X','W','V','U','T','S','R','Q')) {
            if ($used -notcontains $l -and -not (Test-Path "${l}:\")) { $substDrive = $l; break }
        }
        if ($substDrive) {
            subst "${substDrive}:" "$DataRoot" | Out-Null
            if ($LASTEXITCODE -ne 0 -or -not (Test-Path "${substDrive}:\QuickLook.Plugin")) { subst "${substDrive}:" /D | Out-Null; $substDrive = $null }
        }
    }

    Set-Content -LiteralPath (Join-Path $testRoot 'sample.txt') -Value 'hello quicklook' -Encoding ASCII

    Invoke-PreviewCase -Name 'normal-file'   -Path (Join-Path $DataRoot 'QuickLook.config')
    Invoke-PreviewCase -Name 'normal-folder' -Path (Join-Path $DataRoot 'QuickLook.Plugin')

    if ($hasJunc) {
        Invoke-PreviewCase -Name 'junction-folder' -Path $junc
        Invoke-PreviewCase -Name 'junction-file'   -Path (Join-Path $junc 'QuickLook.config')
    }
    else { Add-Result 'junction' 'SKIP' 'mklink /J failed' }

    if ($SkipSubst) { Add-Result 'subst-folder' 'SKIP' 'disabled by -SkipSubst' }
    elseif ($substDrive) { Invoke-PreviewCase -Name 'subst-folder' -Path "${substDrive}:\QuickLook.Plugin" }
    else { Add-Result 'subst-folder' 'SKIP' 'no free drive letter or subst failed' }

    if (-not $SkipNegative) { Invoke-PreviewCase -Name 'negative-txt' -Path (Join-Path $testRoot 'sample.txt') -Expect 'not-manager' }
}
finally {
    try { Close-QuickLookPreview | Out-Null } catch { }
    try { if ($substDrive) { subst "${substDrive}:" /D | Out-Null } } catch { }
    try { if (Test-Path $junc) { cmd /c rmdir "$junc" | Out-Null } } catch { }
    try { if (Test-Path $testRoot) { Remove-Item -LiteralPath $testRoot -Recurse -Force } } catch { }
}

$pass = @($script:results | Where-Object { $_.Status -eq 'PASS' }).Count
$fail = @($script:results | Where-Object { $_.Status -eq 'FAIL' }).Count
$skip = @($script:results | Where-Object { $_.Status -eq 'SKIP' }).Count
Write-Host ''
Write-Host ("TOTAL pass=$pass fail=$fail skip=$skip")
if ($fail -gt 0) { exit 1 } else { exit 0 }