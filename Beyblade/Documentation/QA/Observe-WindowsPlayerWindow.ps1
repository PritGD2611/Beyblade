<#
.SYNOPSIS
Read-only observation of an existing Windows player's native window.
.DESCRIPTION
Does not launch or manipulate a process. Run again after each transition.
Combine native evidence with the player's actual Screen.fullScreenMode log;
window styles/geometry alone cannot prove exclusive fullscreen.
#>
[CmdletBinding(DefaultParameterSetName='Observe')]
param(
    [Parameter(Mandatory=$true,ParameterSetName='Observe')]
    [ValidateRange(1,2147483647)][int]$PlayerPid,
    [Parameter(ParameterSetName='Observe')]
    [ValidateSet('Observe','Borderless','Windowed','Maximized')]
    [string]$Expected = 'Observe',
    [Parameter(ParameterSetName='Observe')]
    [ValidateRange(0,32768)][int]$ClientWidth = 0,
    [Parameter(ParameterSetName='Observe')]
    [ValidateRange(0,32768)][int]$ClientHeight = 0,
    [Parameter(Mandatory=$true,ParameterSetName='Compile')]
    [switch]$CompileOnly
)
$ErrorActionPreference = 'Stop'
if (-not ('BcsWindowObservation' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

public static class BcsWindowObservation
{
    [StructLayout(LayoutKind.Sequential)]
    public struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    public struct Point { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)]
    public struct MonitorInfo
    {
        public int Size;
        public Rect Monitor, Work;
        public uint Flags;
    }

    [DllImport("user32.dll", SetLastError=true)]
    public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("user32.dll", SetLastError=true)]
    public static extern bool GetWindowRect(IntPtr window, out Rect rect);
    [DllImport("user32.dll", SetLastError=true)]
    public static extern bool GetClientRect(IntPtr window, out Rect rect);
    [DllImport("user32.dll", SetLastError=true)]
    public static extern bool ClientToScreen(IntPtr window, ref Point point);
    [DllImport("user32.dll", SetLastError=true)]
    public static extern int GetWindowLong(IntPtr window, int index);
    [DllImport("user32.dll")]
    public static extern bool IsZoomed(IntPtr window);
    [DllImport("user32.dll")]
    public static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")]
    public static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll", SetLastError=true)]
    public static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);
    [DllImport("user32.dll")]
    public static extern uint GetDpiForWindow(IntPtr window);
    [DllImport("user32.dll")]
    public static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);
    [DllImport("user32.dll", SetLastError=true)]
    public static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
    [DllImport("user32.dll")]
    public static extern IntPtr GetWindowDpiAwarenessContext(IntPtr window);
    [DllImport("user32.dll")]
    public static extern int GetAwarenessFromDpiAwarenessContext(IntPtr context);
    [DllImport("shcore.dll")]
    public static extern int GetScaleFactorForMonitor(IntPtr monitor, out int scale);

    public static void Check(bool result, string api)
    {
        if (!result) throw new Win32Exception(Marshal.GetLastWin32Error(), api);
    }
}
'@
}
if ($CompileOnly) {
    Write-Output 'Native observer interop compiled successfully; no window inspected.'
    return
}

function Convert-Rect($rect) {
    [ordered]@{
        left=$rect.Left; top=$rect.Top; right=$rect.Right; bottom=$rect.Bottom
        width=($rect.Right-$rect.Left); height=($rect.Bottom-$rect.Top)
    }
}

$player = Get-Process -Id $PlayerPid
$player.Refresh()
$window = $player.MainWindowHandle
if ($window -eq [IntPtr]::Zero) { throw "PID $PlayerPid has no main window; retry after it is visible." }

# Per-monitor-v2 awareness avoids virtualization of the observer's Win32 coordinates.
# Fail instead of pretending logical pixels are physical when this is unavailable.
$previous = [BcsWindowObservation]::SetThreadDpiAwarenessContext([IntPtr](-4))
[BcsWindowObservation]::Check(($previous -ne [IntPtr]::Zero), 'SetThreadDpiAwarenessContext')
try {
    [uint32]$owner = 0
    [BcsWindowObservation]::Check(([BcsWindowObservation]::GetWindowThreadProcessId($window,[ref]$owner) -ne 0), 'GetWindowThreadProcessId')
    if ($owner -ne $PlayerPid) { throw 'Window owner changed while observing.' }
    $outer = New-Object BcsWindowObservation+Rect
    $client = New-Object BcsWindowObservation+Rect
    $origin = New-Object BcsWindowObservation+Point
    $farCorner = New-Object BcsWindowObservation+Point
    [BcsWindowObservation]::Check([BcsWindowObservation]::GetWindowRect($window,[ref]$outer), 'GetWindowRect')
    [BcsWindowObservation]::Check([BcsWindowObservation]::GetClientRect($window,[ref]$client), 'GetClientRect')
    $origin.X = $client.Left
    $origin.Y = $client.Top
    $farCorner.X = $client.Right
    $farCorner.Y = $client.Bottom
    [BcsWindowObservation]::Check([BcsWindowObservation]::ClientToScreen($window,[ref]$origin), 'ClientToScreen')
    [BcsWindowObservation]::Check([BcsWindowObservation]::ClientToScreen($window,[ref]$farCorner), 'ClientToScreen')
    $client.Left = $origin.X
    $client.Top = $origin.Y
    $client.Right = $farCorner.X
    $client.Bottom = $farCorner.Y

    $monitor = [BcsWindowObservation]::MonitorFromWindow($window,2)
    $info = New-Object BcsWindowObservation+MonitorInfo
    $info.Size = [Runtime.InteropServices.Marshal]::SizeOf($info)
    [BcsWindowObservation]::Check([BcsWindowObservation]::GetMonitorInfo($monitor,[ref]$info), 'GetMonitorInfo')
    $style = [BcsWindowObservation]::GetWindowLong($window,-16)
    $dpi = [BcsWindowObservation]::GetDpiForWindow($window)
    if ($dpi -eq 0) { throw 'GetDpiForWindow returned 0; window may have closed.' }
    [int]$monitorScale = 0
    $scaleResult = [BcsWindowObservation]::GetScaleFactorForMonitor($monitor,[ref]$monitorScale)
    $caption = ($style -band 0x00C00000) -eq 0x00C00000
    $resize = ($style -band 0x00040000) -ne 0
    $maximize = ($style -band 0x00010000) -ne 0
    $zoomed = [BcsWindowObservation]::IsZoomed($window)
    $minimized = [BcsWindowObservation]::IsIconic($window)
    $visible = [BcsWindowObservation]::IsWindowVisible($window)
    $coversMonitor = $client.Left -eq $info.Monitor.Left -and $client.Top -eq $info.Monitor.Top -and $client.Right -eq $info.Monitor.Right -and $client.Bottom -eq $info.Monitor.Bottom
    $withinWork = $client.Left -ge $info.Work.Left -and $client.Top -ge $info.Work.Top -and $client.Right -le $info.Work.Right -and $client.Bottom -le $info.Work.Bottom
    $errors = @()
    if ($Expected -ne 'Observe' -and (-not $visible -or $minimized)) { $errors += 'Expected a visible non-minimized window.' }
    if ($Expected -eq 'Borderless') {
        if ($caption -or $resize -or -not $coversMonitor) { $errors += 'Expected no caption/resizing frame and client covering entire monitor.' }
    }
    if ($Expected -in @('Windowed','Maximized')) {
        if (-not $caption -or -not $resize -or -not $maximize) { $errors += 'Expected caption, resizable frame and maximize box.' }
        if (-not $withinWork) { $errors += 'Expected client within monitor work area.' }
        if ($Expected -eq 'Maximized' -and -not $zoomed) { $errors += 'Expected IsZoomed true.' }
        if ($Expected -eq 'Windowed' -and $zoomed) { $errors += 'Expected restored (non-maximized) window.' }
    }
    if ($ClientWidth -gt 0 -and ($client.Right-$client.Left) -ne $ClientWidth) { $errors += "Client width differs from $ClientWidth." }
    if ($ClientHeight -gt 0 -and ($client.Bottom-$client.Top) -ne $ClientHeight) { $errors += "Client height differs from $ClientHeight." }
    $evidence = [ordered]@{
        utc=[DateTime]::UtcNow.ToString('o'); pid=$PlayerPid; process=$player.ProcessName
        hwnd=('0x{0:X}' -f $window.ToInt64()); expected=$Expected
        window=(Convert-Rect $outer); client=(Convert-Rect $client)
        monitor=(Convert-Rect $info.Monitor); workArea=(Convert-Rect $info.Work)
        primaryMonitor=($info.Flags -band 1) -ne 0
        style=('0x{0:X8}' -f $style)
        caption=$caption; resizable=$resize; maximizeBox=$maximize
        maximized=$zoomed; minimized=$minimized; visible=$visible
        clientCoversMonitor=$coversMonitor; clientWithinWorkArea=$withinWork
        windowDpi=$dpi; windowDpiScale=($dpi/96.0)
        monitorScalePercent=if ($scaleResult -eq 0) { $monitorScale } else { $null }
        monitorScaleHResult=$scaleResult
        windowDpiAwareness=[BcsWindowObservation]::GetAwarenessFromDpiAwarenessContext([BcsWindowObservation]::GetWindowDpiAwarenessContext($window))
        assertionsPassed=($errors.Count -eq 0); errors=$errors
    }
    $evidence | ConvertTo-Json -Depth 5
    if ($errors.Count -gt 0) { throw "Native observation assertions failed: $($errors -join '; ')" }
}
finally {
    [void][BcsWindowObservation]::SetThreadDpiAwarenessContext($previous)
}
