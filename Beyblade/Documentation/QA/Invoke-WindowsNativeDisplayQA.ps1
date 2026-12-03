[CmdletBinding(DefaultParameterSetName='Run')]
param(
    [Parameter(Mandatory=$true,ParameterSetName='Run')][string]$PlayerExe,
    [Parameter(Mandatory=$true,ParameterSetName='Run')][string]$OutputDir,
    [Parameter(Mandatory=$true,ParameterSetName='Compile')][switch]$CompileOnly
)
$ErrorActionPreference='Stop'
if(-not ('BcsNativeQaInput' -as [type])) {
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class BcsNativeQaInput {
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
    [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
    [DllImport("kernel32.dll",SetLastError=true)] static extern uint WaitForSingleObject(IntPtr handle,uint milliseconds);
    [DllImport("user32.dll",SetLastError=true)] public static extern bool AttachThreadInput(uint source,uint target,bool attach);
    [DllImport("user32.dll")] public static extern bool BringWindowToTop(IntPtr hwnd);
    [StructLayout(LayoutKind.Sequential)] public struct Message { public IntPtr hwnd; public uint message; public UIntPtr wParam; public IntPtr lParam; public uint time; public int x,y; public uint lPrivate; }
    [DllImport("user32.dll")] public static extern bool PeekMessage(out Message message,IntPtr hwnd,uint min,uint max,uint remove);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] public static extern IntPtr GetThreadDesktop(uint thread);
    [DllImport("user32.dll",SetLastError=true)] public static extern IntPtr OpenInputDesktop(uint flags,bool inherit,uint access);
    [DllImport("user32.dll")] public static extern bool CloseDesktop(IntPtr desktop);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern bool GetUserObjectInformation(IntPtr handle,int index,System.Text.StringBuilder buffer,int length,out int needed);
    [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr hwnd,int command);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x,int y);
    [StructLayout(LayoutKind.Sequential)] public struct Point { public int X,Y; }
    [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(Point point);
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out Point point);
    [DllImport("user32.dll",SetLastError=true)] static extern IntPtr SendMessageTimeout(IntPtr hwnd,uint msg,UIntPtr wp,IntPtr lp,uint flags,uint timeout,out UIntPtr result);
    public static int CornerHit(IntPtr hwnd,int x,int y) {
        if(x<short.MinValue || x>short.MaxValue || y<short.MinValue || y>short.MaxValue) return -100;
        var point=new Point {X=x,Y=y};
        if(WindowFromPoint(point)!=hwnd) return -101;
        uint packed=(uint)(ushort)x|((uint)(ushort)y<<16);
        UIntPtr result;
        if(SendMessageTimeout(hwnd,0x84,UIntPtr.Zero,new IntPtr(unchecked((int)packed)),3,200,out result)==IntPtr.Zero) return -102;
        return unchecked((int)result.ToUInt64());
    }
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags,uint dx,uint dy,uint data,UIntPtr extra);
    [DllImport("user32.dll")] public static extern void keybd_event(byte key,byte scan,uint flags,UIntPtr extra);
    [DllImport("user32.dll")] public static extern uint MapVirtualKey(uint code,uint mapType);
    [DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    static uint Extended(byte key) { return key >= 0x25 && key <= 0x28 ? 1u : 0u; }
    public static void KeyDown(byte key) { keybd_event(key,(byte)MapVirtualKey(key,0),Extended(key),UIntPtr.Zero); }
    public static void KeyUp(byte key) { keybd_event(key,(byte)MapVirtualKey(key,0),Extended(key)|2u,UIntPtr.Zero); }
    public static uint Owner(IntPtr hwnd) { uint pid; GetWindowThreadProcessId(hwnd,out pid); return pid; }
    public static bool Alive(IntPtr handle) {
        uint result=WaitForSingleObject(handle,0);
        if(result==258) return true; // WAIT_TIMEOUT: process not signalled.
        if(result==0) return false;
        throw new InvalidOperationException("Process handle wait failed: "+result+" / "+Marshal.GetLastWin32Error());
    }
    public sealed class LogResult {
        public string Kind, Text, Stage;
        public int LineNumber, Count;
    }
    public static string WriteStatus(string path,string json,int timeoutMs) {
        string failure=null;
        string temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        string progress="writing temporary status";
        var clock=System.Diagnostics.Stopwatch.StartNew();
        var cancel=new System.Threading.CancellationTokenSource();
        var worker=new System.Threading.Thread(delegate() {
            try {
                System.IO.File.WriteAllText(temporary,json,System.Text.Encoding.UTF8);
                int attempts=0;
                while(!cancel.IsCancellationRequested && clock.ElapsedMilliseconds<timeoutMs) {
                    attempts++;
                    System.Threading.Volatile.Write(ref progress,"atomic replacement attempt="+attempts);
                    try {
                        if(System.IO.File.Exists(path)) System.IO.File.Replace(temporary,path,null);
                        else System.IO.File.Move(temporary,path);
                        failure=null;
                        return;
                    } catch(System.IO.IOException ex) {
                        int code=ex.HResult&0xffff;
                        failure=ex.GetType().Name+": "+ex.Message+" (Win32="+code+", attempt="+attempts+", temp="+temporary+")";
                        System.Threading.Volatile.Write(ref progress,failure);
                        // Sharing/lock violations and ERROR_UNABLE_TO_REMOVE_REPLACED
                        // can occur while another reader has Status.json open.
                        // Never delete either file or fall back to non-atomic writes.
                        if(code!=32 && code!=33 && code!=1175) return;
                        System.IO.File.AppendAllText(path+".retry.log",DateTime.UtcNow.ToString("o")+" "+failure+Environment.NewLine);
                        if(!System.IO.File.Exists(temporary)) return;
                        System.Threading.Thread.Sleep((int)Math.Min(50,Math.Max(0,timeoutMs-clock.ElapsedMilliseconds)));
                    }
                }
                if(failure==null) failure="Status replacement deadline expired; temp="+temporary;
            } catch(Exception ex) {failure=ex.GetType().Name+": "+ex.Message+"; temp="+temporary;}
        });
        worker.IsBackground=true;worker.Start();
        if(worker.Join(Math.Max(0,timeoutMs-(int)clock.ElapsedMilliseconds))){cancel.Dispose();return failure;}
        cancel.Cancel();return "Status file write timed out; "+System.Threading.Volatile.Read(ref progress)+"; temp="+temporary;
    }
    public static LogResult ReadLog(string path,string trace,IntPtr process,int from,string pattern,int timeoutMs) {
        var clock=System.Diagnostics.Stopwatch.StartNew();
        var result=new LogResult();
        string stage="worker start";
        var cancel=new System.Threading.CancellationTokenSource();
        var worker=new System.Threading.Thread(delegate() {
            Action<string> note=delegate(string value) {
                System.Threading.Volatile.Write(ref stage,value);
                // The trace itself is on the bounded worker, never on the waiting thread.
                System.IO.File.AppendAllText(trace,DateTime.UtcNow.ToString("o")+" "+value+Environment.NewLine);
            };
            try {
                note("wait enter offset="+from+" pattern="+(pattern??"<count>")+" deadlineMs="+timeoutMs);
                var exception=new System.Text.RegularExpressions.Regex(@"^\s*(?:Unhandled Exception:\s*)?(?:[\w.]+\.)?\w*Exception\s*:",System.Text.RegularExpressions.RegexOptions.IgnoreCase,TimeSpan.FromMilliseconds(250));
                var marker=String.IsNullOrEmpty(pattern)?null:new System.Text.RegularExpressions.Regex(pattern,System.Text.RegularExpressions.RegexOptions.IgnoreCase,TimeSpan.FromMilliseconds(250));
                while(!cancel.IsCancellationRequested && clock.ElapsedMilliseconds<timeoutMs) {
                    note("read enter "+System.IO.Path.GetFileName(path));
                    var lines=new System.Collections.Generic.List<string>();
                    try {
                        using(var file=new System.IO.FileStream(path,System.IO.FileMode.Open,System.IO.FileAccess.Read,System.IO.FileShare.ReadWrite|System.IO.FileShare.Delete))
                        using(var reader=new System.IO.StreamReader(file)) {
                            if(file.Length>16*1024*1024) throw new System.IO.IOException("QA log exceeds 16 MiB snapshot limit");
                            string line;
                            while((line=reader.ReadLine())!=null) {
                                if(cancel.IsCancellationRequested || clock.ElapsedMilliseconds>=timeoutMs) return;
                                lines.Add(line);
                            }
                        }
                    } catch(System.IO.FileNotFoundException) {} catch(System.IO.DirectoryNotFoundException) {}
                    note("read exit lines="+lines.Count);
                    result.Count=lines.Count;
                    if(marker!=null) {
                        note("exception scan enter offset="+from);
                        for(int i=from;i<lines.Count;i++) if(exception.IsMatch(lines[i])) {
                            result.Kind="exception";result.Text=lines[i].Trim();result.LineNumber=i+1;
                            note("exception scan match line="+(i+1));return;
                        }
                        note("exception scan exit");
                    }
                    note("liveness enter");
                    bool alive=Alive(process);
                    note("liveness exit alive="+alive);
                    if(!alive){result.Kind="exited";return;}
                    if(marker==null){result.Kind="count";return;}
                    note("marker scan enter");
                    for(int i=from;i<lines.Count;i++) if(marker.IsMatch(lines[i])) {
                        result.Kind="matched";result.Text=lines[i];result.LineNumber=i+1;
                        note("marker scan match line="+(i+1));return;
                    }
                    note("marker scan exit no match");
                    System.Threading.Thread.Sleep((int)Math.Min(100,Math.Max(0,timeoutMs-clock.ElapsedMilliseconds)));
                }
                result.Kind="timeout";
            } catch(Exception ex) {result.Kind="error";result.Text=ex.GetType().Name+": "+ex.Message;}
            finally {result.Stage=System.Threading.Volatile.Read(ref stage);}
        });
        worker.IsBackground=true;
        worker.Start();
        // A stalled filesystem, regex, trace or native call cannot extend this wait.
        if(worker.Join(Math.Max(0,timeoutMs-(int)clock.ElapsedMilliseconds))) {
            cancel.Dispose();
            if(result.Kind==null) result.Kind="timeout";
            return result;
        }
        cancel.Cancel();
        return new LogResult {Kind="timeout",Stage=System.Threading.Volatile.Read(ref stage)};
    }
    static string DesktopName(IntPtr handle) {
        if(handle==IntPtr.Zero) return null;
        var buffer=new System.Text.StringBuilder(256); int needed;
        return GetUserObjectInformation(handle,2,buffer,buffer.Capacity*2,out needed) ? buffer.ToString() : null;
    }
    public static string CurrentDesktop() { return DesktopName(GetThreadDesktop(GetCurrentThreadId())); }
    public static string InputDesktop() {
        var handle=OpenInputDesktop(0,false,1);
        if(handle==IntPtr.Zero) return null;
        try { return DesktopName(handle); } finally { CloseDesktop(handle); }
    }
    public static string ActivateOwned(IntPtr hwnd,uint pid,int timeoutMs) {
        if(Owner(hwnd)!=pid) return "owner-mismatch";
        if(GetForegroundWindow()==hwnd) return "already-foreground";
        // All potentially blocking activation/attachment is isolated on this worker.
        // The orchestrator never injects input while an activation worker is live.
        string result="activation-denied";
        var cancelled=new System.Threading.CancellationTokenSource();
        var worker=new System.Threading.Thread(delegate() {
            uint current=GetCurrentThreadId(),foregroundThread=0,targetThread=0;
            bool attachedForeground=false,attachedTarget=false;
            try {
                if(Owner(hwnd)!=pid){result="owner-changed";return;}
                if(IsIconic(hwnd)) ShowWindowAsync(hwnd,9);
                if(cancelled.IsCancellationRequested || Owner(hwnd)!=pid){result="activation-cancelled-or-owner-changed";return;}
                SetForegroundWindow(hwnd);
                if(GetForegroundWindow()==hwnd){result="direct";return;}
                if(cancelled.IsCancellationRequested){result="activation-cancelled";return;}
                uint foregroundPid,targetPid;
                foregroundThread=GetWindowThreadProcessId(GetForegroundWindow(),out foregroundPid);
                targetThread=GetWindowThreadProcessId(hwnd,out targetPid);
                if(targetPid!=pid || targetThread==0 || foregroundThread==0){result="thread-or-owner-unavailable";return;}
                Message message; PeekMessage(out message,IntPtr.Zero,0,0,0);
                if(current!=foregroundThread){
                    attachedForeground=AttachThreadInput(current,foregroundThread,true);
                    if(!attachedForeground){result="foreground-attach-error-"+Marshal.GetLastWin32Error();return;}
                }
                if(cancelled.IsCancellationRequested){result="activation-cancelled";return;}
                if(current!=targetThread && targetThread!=foregroundThread){
                    attachedTarget=AttachThreadInput(current,targetThread,true);
                    if(!attachedTarget){result="target-attach-error-"+Marshal.GetLastWin32Error();return;}
                }
                if(cancelled.IsCancellationRequested || Owner(hwnd)!=pid){result="activation-cancelled-or-owner-changed";return;}
                BringWindowToTop(hwnd);
                if(cancelled.IsCancellationRequested || Owner(hwnd)!=pid){result="activation-cancelled-or-owner-changed";return;}
                SetForegroundWindow(hwnd);
                result=GetForegroundWindow()==hwnd ? "attached-foreground" : "activation-denied";
            } catch(Exception ex) {result="activation-error-"+ex.GetType().Name;}
            finally {
                // Both detach attempts must run even if the first reports failure.
                try {
                    if(attachedTarget && !AttachThreadInput(current,targetThread,false)) result="target-detach-error-"+Marshal.GetLastWin32Error();
                } finally {
                    if(attachedForeground && !AttachThreadInput(current,foregroundThread,false)) result="foreground-detach-error-"+Marshal.GetLastWin32Error();
                }
            }
        });
        worker.IsBackground=true;
        worker.Start();
        if(worker.Join(timeoutMs)){cancelled.Dispose();return result;}
        cancelled.Cancel();
        return "activation-timeout";
    }
}
'@
}
$observer=Join-Path $PSScriptRoot 'Observe-WindowsPlayerWindow.ps1'
if($CompileOnly) { & $observer -CompileOnly; 'Orchestrator interop compiled; no player launched.'; return }
$PlayerExe=(Resolve-Path -LiteralPath $PlayerExe).Path
if([IO.Path]::GetExtension($PlayerExe) -ne '.exe'){throw 'Expected Windows standalone executable.'}
$assembly=Join-Path (Split-Path $PlayerExe) (([IO.Path]::GetFileNameWithoutExtension($PlayerExe))+'_Data/Managed/Assembly-CSharp.dll')
if(!(Test-Path -LiteralPath $assembly)){throw 'Missing standalone managed assembly.'}
if(Test-Path -LiteralPath $OutputDir){throw 'Use a fresh evidence directory.'}
if(Get-Process -Name ([IO.Path]::GetFileNameWithoutExtension($PlayerExe)) -ErrorAction SilentlyContinue){throw 'Close other player instances before native QA.'}
New-Item -ItemType Directory -Path $OutputDir | Out-Null
$OutputDir=(Resolve-Path -LiteralPath $OutputDir).Path
$qaId=[Guid]::NewGuid().ToString('N')
$steps=New-Object 'System.Collections.Generic.List[object]'
$player=$null
$playerHandle=[IntPtr]::Zero
$ownedHwnd=[IntPtr]::Zero
$log=$null
$candidateSeenUtc=$null
$focusAttempts=New-Object 'System.Collections.Generic.List[object]'
$inputReady=$false
$lastInputLogOffset=0
$state=[ordered]@{status='Running';qaId=$qaId;exe=$PlayerExe;exeSha256=(Get-FileHash $PlayerExe).Hash;assemblySha256=(Get-FileHash $assembly).Hash;startedUtc=[DateTime]::UtcNow.ToString('o');steps=$steps;error=$null;finishedUtc=$null}
function Save-State {
    $json=ConvertTo-Json -InputObject $state -Depth 10
    $failure=[BcsNativeQaInput]::WriteStatus((Join-Path $OutputDir 'Status.json'),$json,3000)
    if($failure){throw "Cannot persist QA status: $failure"}
}
function Phase([string]$name) { $state['phase']=$name; $state['phaseStartedUtc']=[DateTime]::UtcNow.ToString('o'); Save-State }
function Require([bool]$condition,[string]$message) { if(!$condition){throw $message} }
function Step([string]$name) { $steps.Add([ordered]@{name=$name;utc=[DateTime]::UtcNow.ToString('o');passed=$true}); Save-State; Write-Host "PASS $name" }
function PreferenceFingerprint([string]$recordKey='display.v2.confirmed') {
    $key=[Microsoft.Win32.Registry]::CurrentUser.OpenSubKey('Software\DefaultCompany\Beyblade')
    if(!$key){return 'absent'}
    try {
        $pattern='^'+[regex]::Escape($recordKey)+'(?:_h\d+)?$'
        $values=@($key.GetValueNames() | Where-Object {$_ -match $pattern} | Sort-Object | ForEach-Object { [ordered]@{name=$_;kind=[string]$key.GetValueKind($_);value=$key.GetValue($_)} })
        if($values.Count -eq 0){return 'absent'}
        $serialized=ConvertTo-Json -InputObject $values -Depth 8 -Compress
        $sha=[Security.Cryptography.SHA256]::Create()
        try { return [Convert]::ToBase64String($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($serialized))) } finally { $sha.Dispose() }
    } finally {$key.Dispose()}
}
function ProductionFingerprint { PreferenceFingerprint 'display.v2.confirmed' }
function Observe-EnginePreferences([string]$stage) {
    # Unity owns these separate Screenmanager values. Observe, never restore or
    # claim they are covered by our application's isolated display record.
    $key=[Microsoft.Win32.Registry]::CurrentUser.OpenSubKey('Software\DefaultCompany\Beyblade')
    $values=@()
    if($key){
        try {
            $values=@($key.GetValueNames() | Where-Object {$_ -match '^Screenmanager(?:\s|$)'} | Sort-Object | ForEach-Object {
                [ordered]@{name=$_;kind=[string]$key.GetValueKind($_);value=$key.GetValue($_)}
            })
        } finally {$key.Dispose()}
    }
    $serialized=ConvertTo-Json -InputObject $values -Depth 8 -Compress
    $sha=[Security.Cryptography.SHA256]::Create()
    try {$fingerprint=[Convert]::ToBase64String($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($serialized)))} finally {$sha.Dispose()}
    if(!$state.Contains('engineDisplayPreferences')){$state['engineDisplayPreferences']=New-Object 'System.Collections.Generic.List[object]'}
    $changed=$state.engineDisplayPreferences.Count -gt 0 -and $fingerprint -ne $state.engineDisplayPreferences[0].fingerprint
    $state.engineDisplayPreferences.Add([ordered]@{stage=$stage;utc=[DateTime]::UtcNow.ToString('o');fingerprint=$fingerprint;changedFromBaseline=$changed;values=$values})
    $state['engineDisplayPreferencesChanged']=($state.engineDisplayPreferencesChanged -eq $true -or $changed)
    Save-State
}
function Mark {
    Phase 'Log: bounded line offset'
    $result=[BcsNativeQaInput]::ReadLog($log,(Join-Path $OutputDir 'LogWaitTrace.log'),$playerHandle,0,$null,3000)
    Require ($result.Kind -eq 'count') "Cannot snapshot log offset ($($result.Kind), $($result.Stage)): $($result.Text)"
    return $result.Count
}
function Wait-Log([int]$from,[string]$pattern,[int]$seconds=12) {
    Phase ('WaitLog: '+$pattern)
    $result=[BcsNativeQaInput]::ReadLog($log,(Join-Path $OutputDir 'LogWaitTrace.log'),$playerHandle,$from,$pattern,($seconds*1000))
    $state['lastLogWait']=[ordered]@{log=$log;pattern=$pattern;from=$from;kind=$result.Kind;stage=$result.Stage;lineNumber=$result.LineNumber;message=$result.Text;utc=[DateTime]::UtcNow.ToString('o')}
    Save-State
    if($result.Kind -eq 'exception'){
        $state['engineException']=[ordered]@{log=$log;lineNumber=$result.LineNumber;message=$result.Text;awaitedMarker=$pattern}
        throw "Engine exception in $([IO.Path]::GetFileName($log)) line $($result.LineNumber): $($result.Text)"
    }
    if($result.Kind -eq 'exited'){throw "Player exited before log marker: $pattern"}
    if($result.Kind -eq 'matched'){return $result.Text}
    throw "Log wait $($result.Kind) ($($result.Stage)): $pattern $($result.Text)"
}
function Window {
    Require ([BcsNativeQaInput]::Alive($playerHandle)) 'Player exited.'
    $hwnd=$ownedHwnd
    Require ($hwnd -ne [IntPtr]::Zero) 'Player has no visible main window.'
    Require ([BcsNativeQaInput]::Owner($hwnd) -eq $player.Id) 'Player window owner changed.'
    return $hwnd
}
function Focus {
    Phase 'Focus: inspect owned window and input desktop'
    $hwnd=Window
    $callerDesktop=[BcsNativeQaInput]::CurrentDesktop()
    $inputDesktop=[BcsNativeQaInput]::InputDesktop()
    $callerSession=(Get-Process -Id $PID).SessionId
    $foregroundBefore=[BcsNativeQaInput]::GetForegroundWindow()
    $attempt=[ordered]@{utc=[DateTime]::UtcNow.ToString('o');playerPid=$player.Id;playerSession=$player.SessionId;callerSession=$callerSession;callerDesktop=$callerDesktop;inputDesktop=$inputDesktop;foregroundPidBefore=[BcsNativeQaInput]::Owner($foregroundBefore);method=$null;focused=$false}
    $focusAttempts.Add($attempt)
    $state['focusAttempts']=$focusAttempts
    Save-State
    Require ($callerSession -eq $player.SessionId -and $callerDesktop -and $callerDesktop -eq $inputDesktop) 'Player and QA must share the unlocked input desktop and session.'
    $attempt.method='checking-foreground'
    Phase 'Focus: bounded owned activation and scoped attachment'
    if([BcsNativeQaInput]::GetForegroundWindow() -eq $hwnd){$attempt.method='already-foreground'}
    else{$attempt.method=[BcsNativeQaInput]::ActivateOwned($hwnd,[uint32]$player.Id,5000)}
    Save-State
    Require ($attempt.method -ne 'activation-timeout') 'Owned window activation timed out; no keyboard input sent.'
    Require ($attempt.method -in @('already-foreground','direct','attached-foreground','activation-denied')) "Owned activation failed or attachment cleanup failed ($($attempt.method)); no keyboard input sent."
    if($attempt.method -eq 'activation-denied'){Write-Host 'Activate the owned QA player window manually; waiting for foreground verification.'}
    Phase 'Focus: verify owned foreground (bounded)'
    $deadline=[DateTime]::UtcNow.AddSeconds(15)
    do {
        if([BcsNativeQaInput]::GetForegroundWindow() -eq $hwnd -and [BcsNativeQaInput]::Owner($hwnd) -eq $player.Id){
            $attempt.focused=$true
            Save-State
            return
        }
        Start-Sleep -Milliseconds 100
    } while([DateTime]::UtcNow -lt $deadline)
    $attempt['foregroundPidAfter']=[BcsNativeQaInput]::Owner([BcsNativeQaInput]::GetForegroundWindow())
    throw "Cannot focus owned player HWND ($($attempt.method)). Run on unlocked interactive Windows desktop or manually activate the player."
}
function Wait-NativeInputReady {
    Phase 'Input: initial readiness'
    Focus
    # The marker must be from this process and isolated GUID, not an earlier launch.
    # Accept a marker already emitted in this fresh log if the game was already focused.
    $pattern='^DISPLAY_NATIVE_QA READY id='+[regex]::Escape($qaId)+' '
    $marker=Wait-Log 0 $pattern 30
    Require ($marker -match '\bfocused=True\b' -and $marker -match '\bscreen=Menu\b' -and $marker -match '\benabled=True\b' -and $marker -match '\bidle=True\b') "Game readiness marker was not ready: $marker"
    Require ([BcsNativeQaInput]::GetForegroundWindow() -eq (Window)) 'Foreground lost after game input readiness marker.'
    $state['inputReadiness']=[ordered]@{log=$log;marker=$marker;observedUtc=[DateTime]::UtcNow.ToString('o');foregroundVerified=$true;playerPid=$player.Id}
    $script:inputReady=$true
    Save-State
}
function Key([byte]$key,[switch]$Alt) {
    Phase ('Input: prepare key 0x{0:X2}' -f $key)
    Require $inputReady 'Native keyboard input attempted before game readiness was verified.'
    Focus
    Require ([BcsNativeQaInput]::GetForegroundWindow() -eq (Window)) 'Foreground lost before keyboard input.'
    $script:lastInputLogOffset=Mark
    Phase ('Input: send key once 0x{0:X2}' -f $key)
    $hwnd=Window
    Require ([BcsNativeQaInput]::GetForegroundWindow() -eq $hwnd) 'Foreground lost immediately before keyboard input.'
    $altDown=$false
    $keyDown=$false
    try {
        if($Alt){[BcsNativeQaInput]::KeyDown(0x12); $altDown=$true; Start-Sleep -Milliseconds 80}
        Require ([BcsNativeQaInput]::GetForegroundWindow() -eq $hwnd -and [BcsNativeQaInput]::Owner($hwnd) -eq $player.Id) 'Foreground or owner lost before key down.'
        [BcsNativeQaInput]::KeyDown($key)
        $keyDown=$true
        Start-Sleep -Milliseconds 100
    } finally {
        if($keyDown){[BcsNativeQaInput]::KeyUp($key)}
        if($altDown){[BcsNativeQaInput]::KeyUp(0x12)}
    }
    Start-Sleep -Milliseconds 150
}
function Observe([string]$name,[string]$expected='Observe') {
    Phase ('Observe: '+$name)
    $evidencePath=Join-Path $OutputDir ($name+'.json')
    # Tee JSON before a failed observer assertion throws, preserving evidence.
    $raw=& $observer -PlayerPid $player.Id -Expected $expected | Tee-Object -FilePath $evidencePath
    $value=($raw -join [Environment]::NewLine) | ConvertFrom-Json
    Require ([bool]$value.assertionsPassed) "Native assertion failed: $name"
    return $value
}
function Same-Client($a,$b,[string]$label,[int]$tolerance=2) {
    foreach($property in @('left','top','width','height')){
        Require ([Math]::Abs([int]$a.client.$property-[int]$b.client.$property) -le $tolerance) "$label differs in client $property"
    }
}
function Verify-Engine($from,[string]$mode,$snapshot) {
    $pattern='^DISPLAY verified '+[regex]::Escape($mode)+' '+$snapshot.client.width+'x'+$snapshot.client.height+' @ \d+/\d+'
    [void](Wait-Log $from $pattern)
}
function Start-Player([string]$stage) {
    Phase ('Launch: '+$stage)
    $script:inputReady=$false
    $script:log=Join-Path $OutputDir ($stage+'.log')
    $argv=@('-display-native-qa','-display-native-qa-id',$qaId,'-logFile',('"'+$script:log+'"'))
    $script:player=Start-Process -FilePath $PlayerExe -WorkingDirectory (Split-Path $PlayerExe) -ArgumentList $argv -PassThru
    $script:playerHandle=$player.Handle
    $script:ownedHwnd=[IntPtr]::Zero
    [void](Wait-Log 0 ('^DISPLAY native QA persistence key=display\.v2\.qa\.'+[regex]::Escape($qaId)+'$') 30)
    $startup=Wait-Log 0 '^DISPLAY Display settings verified\.' 30
    Require ($startup -notmatch 'Preferences could not be saved') 'Startup verification reported a preference save failure.'
    Require ((PreferenceFingerprint ('display.v2.qa.'+$qaId)) -ne 'absent') 'Isolated QA preference record was not persisted.'
    Phase 'Launch: acquire initial owned HWND'
    $deadline=[DateTime]::UtcNow.AddSeconds(15)
    do {
        $player.Refresh()
        $script:ownedHwnd=$player.MainWindowHandle
        if($ownedHwnd -ne [IntPtr]::Zero){break}
        Start-Sleep -Milliseconds 100
    } while([DateTime]::UtcNow -lt $deadline)
    [void](Window)
    $state['ownedHwnd']=('0x{0:X}' -f $ownedHwnd.ToInt64())
    Save-State
    Start-Sleep -Milliseconds 500
}
function Candidate([string]$name,[string]$mode,[string]$expected,[switch]$Alt) {
    if($Alt){Key 0x0D -Alt; $before=$lastInputLogOffset}else{
        Key 0x7A
        $before=$lastInputLogOffset
        # Require the real handler edge, once, from this launch and GUID. No retry.
        $edge=Wait-Log $before ('^DISPLAY_NATIVE_QA F11_EDGE id='+[regex]::Escape($qaId)+' ') 8
        Require ($edge -match '\baccepted=True\b' -and $edge -match '\bfocused=True\b' -and $edge -match '\bcurrent=True\b' -and $edge -match '\benabled=True\b') "F11 edge rejected or not received on the focused current keyboard: $edge"
        if(!$state.Contains('f11Edges')){$state['f11Edges']=New-Object 'System.Collections.Generic.List[object]'}
        $state.f11Edges.Add([ordered]@{name=$name;log=$log;marker=$edge;utc=[DateTime]::UtcNow.ToString('o')})
        Save-State
    }
    [void](Wait-Log $before '^DISPLAY Keep these settings\? Reverting in 15 s\.' 8)
    $script:candidateSeenUtc=[DateTime]::UtcNow
    Start-Sleep -Milliseconds 250
    $candidate=Observe $name $expected
    Verify-Engine $before $mode $candidate
    return $candidate
}
function Keep {
    $before=Mark
    # Revert is deliberately selected by default. Left moves to Keep.
    Key 0x25
    Key 0x0D
    $kept=Wait-Log $before '^DISPLAY Display settings kept\.' 5
    Require ($kept -notmatch 'Preferences could not be saved') 'Keep verified but persistence failed.'
}
function Restore([string]$name,[string]$mode,[string]$expected,[switch]$Timeout) {
    $before=Mark
    if(!$Timeout){Key 0x1B}
    $revertStart=Wait-Log $before '^DISPLAY Reverting to previously confirmed display settings\.' 20
    if($Timeout){
        Require ($null -ne $candidateSeenUtc) 'No candidate timer start recorded.'
        $elapsed=([DateTime]::UtcNow-$candidateSeenUtc).TotalSeconds
        $state['timeoutRevertElapsedSeconds']=$elapsed
        Require ($elapsed -ge 13.5 -and $elapsed -le 18) "Timeout began outside the expected 15-second interval ($elapsed s)."
    }
    $restoredStatus=Wait-Log $before '^DISPLAY Previous display settings restored\.' 23
    Require ($restoredStatus -notmatch 'Preferences could not be saved') 'Revert verified but persistence failed.'
    $restored=Observe $name $expected
    Verify-Engine $before $mode $restored
    return $restored
}
function Close-Player {
    Phase 'Close: owned player'
    Require ($player.CloseMainWindow()) 'Graceful native window close failed.'
    Require ($player.WaitForExit(15000)) 'Player did not exit after normal close.'
    Require ($player.ExitCode -eq 0) "Player exited with $($player.ExitCode)."
}
function Drag-Resize($snapshot) {
    Phase 'Resize: prepare owned window'
    Focus
    Require ([BcsNativeQaInput]::GetForegroundWindow() -eq (Window)) 'Foreground lost before mouse input.'
    Phase 'Resize: drag owned window'
    $prior=[BcsNativeQaInput]::SetThreadDpiAwarenessContext([IntPtr](-4))
    Require ($prior -ne [IntPtr]::Zero) 'Cannot establish physical DPI input coordinates.'
    $held=$false
    $dragTrace=New-Object 'System.Collections.Generic.List[object]'
    $state['dragTrace']=$dragTrace
    try {
        # Drag inward by 96 pixels; requires sufficient original client size.
        Require ($snapshot.client.width -gt 1120 -and $snapshot.client.height -gt 672) 'Window too small for fixed inward resize fixture.'
        $hwnd=Window
        Require ([BcsNativeQaInput]::GetForegroundWindow() -eq $hwnd) 'Foreground lost immediately before resize cursor movement.'
        # The outer rect includes invisible DWM resize borders. Verify the actual
        # pointer target and nonclient bottom-right hit before any mouse input.
        $x=0;$y=0;$found=$false
        foreach($inset in @(4,6,2,8)){
            $cx=[int]$snapshot.window.right-$inset;$cy=[int]$snapshot.window.bottom-$inset
            Require ([BcsNativeQaInput]::GetForegroundWindow() -eq $hwnd -and [BcsNativeQaInput]::Owner($hwnd) -eq $player.Id) 'Foreground or owner lost during corner hit-test.'
            $hit=[BcsNativeQaInput]::CornerHit($hwnd,$cx,$cy)
            $dragTrace.Add([ordered]@{stage='corner-probe';utc=[DateTime]::UtcNow.ToString('o');x=$cx;y=$cy;hit=$hit})
            if($hit -eq 17){$x=$cx;$y=$cy;$found=$true;break}
        }
        Save-State
        Require $found 'No owned bottom-right resize hit (HTBOTTOMRIGHT); no mouse button pressed.'
        Require ([BcsNativeQaInput]::SetCursorPos($x,$y)) 'Cannot position resize cursor.'
        $point=New-Object BcsNativeQaInput+Point
        Require ([BcsNativeQaInput]::GetCursorPos([ref]$point) -and $point.X -eq $x -and $point.Y -eq $y) 'Resize cursor did not reach verified point.'
        Require ([BcsNativeQaInput]::CornerHit($hwnd,$x,$y) -eq 17) 'Owned resize corner changed before mouse down.'
        Require ([BcsNativeQaInput]::GetForegroundWindow() -eq $hwnd -and [BcsNativeQaInput]::Owner($hwnd) -eq $player.Id) 'Foreground or owner lost before mouse down.'
        [BcsNativeQaInput]::mouse_event(2,0,0,0,[UIntPtr]::Zero); $held=$true
        Start-Sleep -Milliseconds 200
        for($i=1;$i -le 6;$i++){
            $fg=[BcsNativeQaInput]::GetForegroundWindow();$owner=[BcsNativeQaInput]::Owner($hwnd)
            $point=New-Object BcsNativeQaInput+Point
            $cursorKnown=[BcsNativeQaInput]::GetCursorPos([ref]$point)
            $dragTrace.Add([ordered]@{stage='before-move';utc=[DateTime]::UtcNow.ToString('o');index=$i;foreground=('0x{0:X}' -f $fg.ToInt64());foregroundPid=[BcsNativeQaInput]::Owner($fg);expectedHwnd=('0x{0:X}' -f $hwnd.ToInt64());expectedPid=$player.Id;owner=$owner;cursorKnown=$cursorKnown;x=$point.X;y=$point.Y})
            Require ($fg -eq $hwnd -and $owner -eq $player.Id) 'Foreground or owner lost during drag.'
            Require ([BcsNativeQaInput]::SetCursorPos(($x-16*$i),($y-16*$i))) 'Resize cursor movement failed.'
            Start-Sleep -Milliseconds 80
        }
    } finally {
        if($held){[BcsNativeQaInput]::mouse_event(4,0,0,0,[UIntPtr]::Zero)}
        [void][BcsNativeQaInput]::SetThreadDpiAwarenessContext($prior)
        Save-State
    }
    Start-Sleep -Milliseconds 1600
}
$productionBefore=ProductionFingerprint
$state['productionFingerprintBefore']=$productionBefore
$state['isolatedFingerprintBefore']=PreferenceFingerprint ('display.v2.qa.'+$qaId)
Require ($state.isolatedFingerprintBefore -eq 'absent') 'Fresh QA key already exists.'
Save-State
try {
    Observe-EnginePreferences 'BeforeFresh'
    Start-Player 'Fresh'
    Observe-EnginePreferences 'FreshStartup'
    Require ((ProductionFingerprint) -eq $productionBefore) 'Production display record changed at QA startup.'
    $fresh=Observe '01-fresh-borderless' Borderless
    Verify-Engine 0 FullScreenWindow $fresh
    Step 'Fresh isolated native borderless startup'
    Wait-NativeInputReady
    $windowed=Candidate '02-f11-windowed-candidate' Windowed Windowed
    Keep
    $windowed=Observe '03-kept-windowed' Windowed
    Step 'F11 enters windowed and Keep commits'
    Drag-Resize $windowed
    $resized=Observe '04-drag-resized' Windowed
    Require ($resized.client.width -lt $windowed.client.width -and $resized.client.height -lt $windowed.client.height) 'Actual drag did not reduce both client dimensions.'
    Step 'Native mouse drag changes client geometry'
    Phase 'Maximize: request native maximize'
    [void][BcsNativeQaInput]::ShowWindowAsync((Window),3)
    Start-Sleep -Milliseconds 1000
    $max=Observe '05-maximized' Maximized
    Require ($max.client.width -gt $resized.client.width -or $max.client.height -gt $resized.client.height) 'Maximize did not enlarge client.'
    Phase 'Maximize: restore native window'
    [void][BcsNativeQaInput]::ShowWindowAsync((Window),9)
    Start-Sleep -Milliseconds 1600
    $restored=Observe '06-restored' Windowed
    Same-Client $resized $restored 'Maximize/restore'
    Step 'Native maximize and restore preserve restored geometry'
    [void](Candidate '07-alt-enter-borderless' FullScreenWindow Borderless -Alt)
    $reverted=Restore '08-escape-reverted' Windowed Windowed
    Same-Client $resized $reverted 'Explicit Revert'
    Step 'Alt+Enter changes mode and Escape reverts'
    [void](Candidate '09-timeout-candidate' FullScreenWindow Borderless)
    $timedOut=Restore '10-timeout-reverted' Windowed Windowed -Timeout
    Same-Client $resized $timedOut 'Timeout Revert'
    Step 'Unconfirmed candidate auto-reverts after countdown'
    [void](Candidate '11-alt-enter-borderless' FullScreenWindow Borderless -Alt)
    Keep
    [void](Observe '12-kept-borderless' Borderless)
    $back=Candidate '13-f11-window-restored' Windowed Windowed
    Same-Client $resized $back 'Hotkey window restoration'
    Keep
    Step 'Both hotkeys keep modes and restore previous window geometry'
    Phase 'Focus: minimize native window'
    [void][BcsNativeQaInput]::ShowWindowAsync((Window),6)
    Start-Sleep -Milliseconds 500
    # Minimized processes may have no MainWindowHandle; retain prior HWND.
    Require ([BcsNativeQaInput]::GetForegroundWindow() -ne [IntPtr]([Convert]::ToInt64($back.hwnd.Substring(2),16))) 'Minimize did not cause loss of foreground.'
    Phase 'Focus: restore minimized window'
    [void][BcsNativeQaInput]::ShowWindowAsync([IntPtr]([Convert]::ToInt64($back.hwnd.Substring(2),16)),9)
    Start-Sleep -Milliseconds 500
    Focus
    $afterFocus=Observe '14-focus-restored' Windowed
    Same-Client $resized $afterFocus 'Minimize/focus restoration'
    Step 'Minimize loses focus; restore regains focus and geometry'
    Close-Player
    Observe-EnginePreferences 'AfterFreshClose'
    $state['isolatedFingerprintAfterFirstRun']=PreferenceFingerprint ('display.v2.qa.'+$qaId)
    Require ($state.isolatedFingerprintAfterFirstRun -ne 'absent') 'First run did not persist the isolated QA record.'
    Require ((ProductionFingerprint) -eq $productionBefore) 'Production display record changed during first QA process.'
    Start-Player 'Restart'
    Observe-EnginePreferences 'RestartStartup'
    $restart=Observe '15-restart-windowed' Windowed
    Verify-Engine 0 Windowed $restart
    Same-Client $resized $restart 'Restart persistence'
    Step 'Graceful restart restores kept window geometry'
    Close-Player
    Observe-EnginePreferences 'AfterRestartClose'
    $state['isolatedFingerprintAfterRestart']=PreferenceFingerprint ('display.v2.qa.'+$qaId)
    $state['productionFingerprintAfter']=ProductionFingerprint
    Require ((ProductionFingerprint) -eq $productionBefore) 'Production display record changed during QA.'
    Step 'Production display preference fingerprint unchanged'
    $state.status='Passed'
    $state['phase']='Completed'
} catch {
    $state.status='Failed'
    $state.error=$_.ToString()
    try {Save-State} catch {Write-Warning $_.ToString()}
    throw
} finally {
    # Close only the process started by this script, never unrelated applications.
    if($player){
        $cleanup=[ordered]@{pid=$player.Id;closeRequested=$false;exited=$false;exitCode=$null;error=$null}
        $state['cleanup']=$cleanup
        try {Save-State} catch {Write-Warning $_.ToString()}
        try {
            $player.Refresh()
            if(!$player.HasExited){
                $cleanup.closeRequested=$player.CloseMainWindow()
                if(!$player.WaitForExit(15000)){$cleanup.error='Player did not exit after normal close; manual cleanup required.'}
            }
            $cleanup.exited=$player.HasExited
            if($cleanup.exited){$cleanup.exitCode=$player.ExitCode}
        } catch { $cleanup.error=$_.ToString() }
        $state['cleanup']=$cleanup
        if($cleanup.error){Write-Warning $cleanup.error}
    }
    if($state.status -eq 'Failed'){
        try {
            $state['productionFingerprintAfterFailureCleanup']=ProductionFingerprint
            $state['isolatedFingerprintAfterFailureCleanup']=PreferenceFingerprint ('display.v2.qa.'+$qaId)
            $state['productionFingerprintUnchangedAfterFailureCleanup']=($state.productionFingerprintAfterFailureCleanup -eq $productionBefore)
        } catch {$state['failureCleanupFingerprintError']=$_.ToString();Write-Warning ('Failure cleanup fingerprint read failed: '+$_.ToString())}
        try {Observe-EnginePreferences 'AfterFailureCleanup'} catch {Write-Warning ('Engine preference observation failed: '+$_.ToString())}
    }
    $state.finishedUtc=[DateTime]::UtcNow.ToString('o')
    try {Save-State} catch {if($state.status -eq 'Failed'){Write-Warning $_.ToString()}else{throw}}
}
