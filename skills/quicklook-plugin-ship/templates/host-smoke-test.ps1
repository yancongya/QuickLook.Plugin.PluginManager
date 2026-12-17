<#
.SYNOPSIS
  Template: real QuickLook host smoke test driven by QuickLook's own named pipe.

.DESCRIPTION
  Copy into a plugin repo (e.g. Scripts/test-host.ps1) and fill in -ExpectedTitle and the paths.
  Requires: QuickLook running, the plugin under test installed under its data root.

  Protocol (from QuickLook source, PipeServerManager / ViewWindowManager):
    pipe name : QuickLook.App.Pipe.<current user SID>
    Toggle|<absolute path>|  -> ViewWindowManager.TogglePreview(path)   (same entry the Space hotkey uses)
    Close                    -> ViewWindowManager.ClosePreview()
  Each message is one line "message|path|options" written as UTF-8 WITHOUT BOM.
  A BOM in front of the first message makes QuickLook ignore it silently.

  Do NOT drive previews by faking Explorer selection + Space key: QuickLook's global keyboard
  hook suppresses valid keys for 1s after any non-whitelisted key, and focus/auto-close timing
  is not deterministic.

.EXAMPLE
  # Build the link scenarios first, then run; clean up afterwards.
  cmd /c mklink /J "$env:TEMP\ql-host-test\junc" "$env:APPDATA\pooi.moe\QuickLook"
  subst Q: "$env:APPDATA\pooi.moe\QuickLook"
  powershell -ExecutionPolicy Bypass -File Scripts\test-host.ps1 `
      -ExpectedTitle 'My Plugin' `
      -PositivePaths @("$env:APPDATA\pooi.moe\QuickLook\QuickLook.Plugin\MyFile.ext", "$env:TEMP\ql-host-test\junc\QuickLook.Plugin") `
      -NegativePaths @("$env:TEMP\ql-host-test\other.txt")
  subst Q: /D
  cmd /c rmdir "$env:TEMP\ql-host-test\junc"

.NOTES
  Exit code 0 = no failures, 1 = at least one failure.
#>
param(
    [Parameter(Mandatory = $true)] [string]$ExpectedTitle,
    [Parameter(Mandatory = $true)] [string[]]$PositivePaths,
    [string[]]$NegativePaths = @(),
    [string]$ScreenshotDir = (Join-Path $env:TEMP 'ql-host-smoke-shots')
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
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }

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

    public static IntPtr FindVisibleContaining(uint pid, string keyword)
    {
        IntPtr found = IntPtr.Zero;
        EnumWindows((h, l) =>
        {
            uint p; GetWindowThreadProcessId(h, out p);
            if (p != pid || !IsWindowVisible(h)) return true;
            if (Title(h).IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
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
            if (Title(h).StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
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
    Write-Host ("{0,-5} {1,-22} {2}" -f $status, $name, $detail) -ForegroundColor $color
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
        # UTF-8 without BOM: a BOM would prefix the first message and QuickLook would ignore it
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
    param([string]$Name, [string]$Path, [string]$Expect = 'hit')   # 'hit' | 'miss'
    $qlPid = Get-QlPid
    try {
        Close-QuickLookPreview | Out-Null
        Send-QuickLookMessage 'QuickLook.App.PipeMessages.Toggle' $Path ''

        if ($Expect -eq 'hit') {
            $target = [IntPtr]::Zero
            $sw = [System.Diagnostics.Stopwatch]::StartNew()
            while ($sw.ElapsedMilliseconds -lt 6000) {
                $target = [QlHostWin]::FindVisibleContaining($qlPid, $ExpectedTitle)
                if ($target -ne [IntPtr]::Zero) { break }
                Start-Sleep -Milliseconds 150
            }
            if ($target -eq [IntPtr]::Zero) {
                $titles = [QlHostWin]::VisibleTitles($qlPid) -join ' | '
                throw "Expected preview did not appear within 6s. Visible QuickLook windows: [$titles]"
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
            $sw = [System.Diagnostics.Stopwatch]::StartNew()
            while ($sw.ElapsedMilliseconds -lt 1500) {
                if ([QlHostWin]::FindVisibleContaining($qlPid, $ExpectedTitle) -ne [IntPtr]::Zero) { break }
                Start-Sleep -Milliseconds 150
            }
            $hit = [QlHostWin]::FindVisibleContaining($qlPid, $ExpectedTitle)
            Close-QuickLookPreview | Out-Null
            if ($hit -ne [IntPtr]::Zero) { throw "Own plugin handled a path it should ignore: $Path" }
            Add-Result $Name 'PASS' 'not handled by this plugin'
        }
    }
    catch {
        Add-Result $Name 'FAIL' $_.Exception.Message
        try { Close-QuickLookPreview | Out-Null } catch { }
    }
}

try {
    $null = Get-QlPid
    $i = 0
    foreach ($path in $PositivePaths) {
        $i++
        Invoke-PreviewCase -Name ("positive-{0}" -f $i) -Path $path -Expect 'hit'
    }
    $i = 0
    foreach ($path in $NegativePaths) {
        $i++
        Invoke-PreviewCase -Name ("negative-{0}" -f $i) -Path $path -Expect 'miss'
    }
}
finally {
    try { Close-QuickLookPreview | Out-Null } catch { }
}

$pass = @($script:results | Where-Object { $_.Status -eq 'PASS' }).Count
$fail = @($script:results | Where-Object { $_.Status -eq 'FAIL' }).Count
Write-Host ''
Write-Host ("TOTAL pass=$pass fail=$fail")
if ($fail -gt 0) { exit 1 } else { exit 0 }