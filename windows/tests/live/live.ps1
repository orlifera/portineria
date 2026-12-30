. "$PSScriptRoot/kit.ps1"
Snapshot 'panel-light' '{}' @{ PORTINERIA_LOOK = 'light' }
Snapshot 'panel-dark-others' '{"others":true,"count":false}' @{ PORTINERIA_LOOK = 'dark' }
Snapshot 'panel-empty' '{}' @{ PORTINERIA_LOOK = 'light'; PORTINERIA_SHOW = 'empty' }
Snapshot 'panel-stubborn' '{}' @{ PORTINERIA_LOOK = 'dark'; PORTINERIA_SHOW = 'stubborn' }
Snapshot 'panel-stopped-light' '{}' @{ PORTINERIA_LOOK = 'light'; PORTINERIA_SHOW = 'stopped' }
Snapshot 'panel-stopped-dark' '{}' @{ PORTINERIA_LOOK = 'dark'; PORTINERIA_SHOW = 'stopped' }
Snapshot 'panel-stubborn-light' '{"others":true}' @{ PORTINERIA_LOOK = 'light'; PORTINERIA_SHOW = 'stubborn' }

# Real servers in sample projects. Each notes who asked, and says goodbye when it gets Ctrl+C.
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
Add-Type 'using System; using System.Runtime.InteropServices; public static class Con { [DllImport("kernel32.dll")] public static extern bool SetConsoleCtrlHandler(IntPtr h, bool add); }'
[Con]::SetConsoleCtrlHandler([IntPtr]::Zero, $false) | Out-Null # a program started where Ctrl+C is ignored would ignore it too
$Code = "$env:USERPROFILE/code"; $Node = (Get-Command node).Source; $Python = (Get-Command python).Source; $script:Servers = @()
$Js = @'
const fs = require('fs'), http = require('http'), [port, how, host] = process.argv.slice(2), at = process.env.NOTES || '.';
http.createServer((q, r) => { fs.appendFileSync(at + '/asked.txt', q.url + ' ' + q.headers['user-agent'] + '\n'); r.end('hello from ' + port); }).listen(+port, host || undefined);
process.on('SIGINT', () => { fs.writeFileSync(at + '/bye.txt', 'bye'); if (how !== 'stubborn') process.exit(0); });
'@
function Project($name, $marker = 'package.json', $text = '{"private":true,"scripts":{"dev":"node server.js 3400"}}') {
  $d = "$Code/$name"; New-Item -ItemType Directory -Force $d | Out-Null; [IO.File]::WriteAllText("$d/$marker", $text); [IO.File]::WriteAllText("$d/server.js", $Js); return (Resolve-Path $d).Path
}
function Serve($folder, $program, [string[]]$arguments, $style = 'Hidden') { $p = Start-Process $program $arguments -WorkingDirectory $folder -WindowStyle $style -PassThru; $script:Servers += $p; return $p }
function Answers($port, $where = '127.0.0.1') { try { (Invoke-WebRequest "http://${where}:$port/" -TimeoutSec 3 -UseBasicParsing).StatusCode -eq 200 } catch { $false } }
function Taken($port) { [bool](Get-NetTCPConnection -State Listen -LocalPort $port -ErrorAction Ignore) }
function RunCli { $o = (& $Exe @args 2>&1 | Out-String).Trim(); $script:Code1 = $LASTEXITCODE; return $o }
function Listed { return @(RunCli list --json | ConvertFrom-Json) }

$bakery = Project 'bakery-site'; $gentle = Serve $bakery $Node 'server.js', '3100'
$tide = Project 'tide-clock' 'pyproject.toml' '[project]'; $py = Serve $tide $Python '-m', 'http.server', '3101', '--bind', '127.0.0.1'
$house = Project 'lighthouse'; New-Item -ItemType Directory -Force "$house/.git" | Out-Null
$design = Project 'lighthouse/design'; $six = Serve $design $Node 'server.js', '3102', '-', '::1'
$map = Project 'photo-map'; $stubborn = Serve $map $Node 'server.js', '3103', 'stubborn'
# In Python, because Node takes its children down with it. In a shell, so that the server is ended without Ctrl+C.
$pier = Project 'pier'; $upper = Serve $pier $Node 'server.js', '3051'; $lake = Project 'lake'; $lower = Serve $lake $Node 'server.js', '3052'; $hill = Project 'hill'
$fam = Project 'family' 'pyproject.toml' '[project]'
[IO.File]::WriteAllText("$fam/app.py", @'
import http.server, subprocess, sys
for name, command in ('child', [sys.executable, '-c', 'import time; time.sleep(9999)']), ('opened', ['notepad.exe']): open(name + '.txt', 'w').write(str(subprocess.Popen(command).pid))
http.server.HTTPServer(('127.0.0.1', 3104), http.server.SimpleHTTPRequestHandler).serve_forever()
'@)
$famShell = Serve $fam 'cmd.exe' '/k', "`"$Python`" app.py"
$tools = New-Item -ItemType Directory -Force 'C:/tools/agent'; [IO.File]::WriteAllText("$tools/cli.js", $Js); $agent = Serve $bakery $Node "$tools\cli.js", '3105'
# Programs built inside a project: one for a console, one with windows, and a 32-bit one.
$built = Project 'mill-wheel' 'Cargo.toml' ''
[IO.File]::WriteAllText("$built/main.cs", 'using System; using System.IO; using System.Net; using System.Net.Sockets; class P { static void Main(string[] a) { File.WriteAllText("bits" + a[0] + ".txt", (IntPtr.Size * 8).ToString()); new TcpListener(IPAddress.Loopback, int.Parse(a[0])).Start(); System.Threading.Thread.Sleep(-1); } }')
foreach ($k in @('exe', 'x64', 'console'), @('winexe', 'x64', 'desk'), @('exe', 'x86', 'small')) { & "$env:windir/Microsoft.NET/Framework64/v4.0.30319/csc.exe" /nologo "/target:$($k[0])" "/platform:$($k[1])" "/out:$built\$($k[2]).exe" "$built\main.cs" }
$api = Serve $built "$built\console.exe" '3107'; $desk = Serve $built "$built\desk.exe" '3108'; $small = Serve $built "$built\small.exe" '3106'
# The usual way: npm in a shell that you type in. Another server runs in the same console.
$shop = Project 'corner-shop'; $other = Project 'neighbour'
[IO.File]::WriteAllText("$shop/start.cmd", "@start `"`" /b /d `"$other`" node server.js 3401`r`n@call npm run dev`r`n")
$shell = Serve $shop 'cmd.exe' '/k', 'start.cmd'
Check 'the sample servers run' (Until 60 { (3051, 3052, 3100, 3101, 3103, 3104, 3105, 3106, 3107, 3108, 3400, 3401 | Where-Object { -not (Taken $_) }).Count -eq 0 -and (Answers 3102 '[::1]') }) "$(3100..3108 + 3400, 3401 | Where-Object { -not (Taken $_) })"

$list = Listed; $list | Format-Table port, project, kind, network, path | Out-String -Width 200
function Of($port) { $list | Where-Object port -eq $port }
Check 'it knows the project of a Node server' ((Of 3100).project -eq 'bakery-site' -and (Of 3100).path -eq $bakery -and (Of 3100).network)
Check 'and of a Python server, only for this PC' ((Of 3101).project -eq 'tide-clock' -and (Of 3101).kind -eq 'Python' -and -not (Of 3101).network)
Check 'a server on IPv6 only, in a part of a repository' ((Of 3102).project -eq 'lighthouse / design' -and -not (Of 3102).network)
Check 'a 32-bit server' ((Get-Content "$built/bits3106.txt") -eq '32' -and (Get-Content "$built/bits3107.txt") -eq '64' -and (Of 3106).project -eq 'mill-wheel' -and (Of 3106).path -eq $built)
Check 'a program built in the project' ((Of 3107).project -eq 'mill-wheel'); Check 'but not one with windows' (-not (Of 3108))
Check 'npm in a shell' ((Of 3400).project -eq 'corner-shop' -and (Of 3401).project -eq 'neighbour')
Check 'an agent on Node in a project is no server' (-not (Of 3105))
$said = RunCli stop 3105; Check 'and is not stopped' ($Code1 -eq 1 -and $said -match 'no dev server' -and (Answers 3105)) $said
$said = RunCli stop 135; Check 'nor is Windows' ($Code1 -eq 1 -and $said -match 'no dev server' -and (Taken 135)) $said
$said = RunCli stop 3999; Check 'a free port is free' ($Code1 -eq 1 -and $said -match 'Nothing listens') $said
$text = RunCli list; Check 'the list as text' ($text -match "3100\tbakery-site\t-\t(just started|\d+ min)") $text

# The app itself.
function AtTheClock { $r = New-Object Win+Rect; [Win]::GetWindowRect($h, [ref]$r) | Out-Null; $a = [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea; $r.Top -ge $a.Top -and $r.Right -eq $a.Right - 12 -and $r.Bottom -eq $a.Bottom - 12 }
$app = StartApp 'real' '{"others":true}' @{ PORTINERIA_PANEL = '1'; PORTINERIA_KEEP = '1'; PORTINERIA_LOOK = 'light' }; Start-Sleep 6
$h = [Win]::Of($app.Id) | Where-Object { [Win]::Title($_) -eq 'Portineria' -and [Win]::OnScreen($_, 200) } | Select-Object -First 1
Check 'the panel is open' ([bool]$h); Check 'whole, and next to the clock' (AtTheClock); Picture 'panel-real' | Out-Null; TrayPicture $app 'tray-number'
$ui = [System.Windows.Automation.AutomationElement]::FromHandle($h)
function Find1($name) { $ui.FindFirst('Descendants', (New-Object System.Windows.Automation.PropertyCondition ([System.Windows.Automation.AutomationElement]::NameProperty), $name)) }
function Middle($name) { $r = (Find1 $name).Current.BoundingRectangle; return "$([int]($r.X + $r.Width / 2)) $([int]($r.Y + $r.Height / 2))" }
function PointAt($name) { $x, $y = (Middle $name) -split ' '; [Win]::SetCursorPos($x, $y) | Out-Null }
function ClickHere { [Win]::mouse_event(2, 0, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 60; [Win]::mouse_event(4, 0, 0, 0, [UIntPtr]::Zero) }
# Brings a button into view, puts the pointer on it, waits until the list is at rest, looks where it is now and clicks.
function Press($name) {
  # Right after a change Windows may not know the new buttons yet.
  Until 5 { [bool](Find1 $name) } | Out-Null; $b = Find1 $name; if (-not $b) { "  --    no button: $name"; return }
  if ($b.Current.IsOffscreen) { try { $b.SetFocus() } catch { }; Start-Sleep 1; $b = Find1 $name }
  PointAt $name; Start-Sleep -Milliseconds 900; if (-not (Find1 $name)) { "  --    gone before the click: $name"; return }; PointAt $name; ClickHere
}
$n = $list.Count; Check 'it says how many there are' ([bool](Find1 "$n servers")) "$n"

# The list must not move under the pointer: a server above the one aimed at ends, another one starts, and then comes the click.
$all = 3051, 3052, 3100, 3101, 3103, 3104, 3105, 3106, 3107, 3108, 3400, 3401
PointAt 'Stop lake, port 3052'; Start-Sleep 3; $spot = Middle 'Stop lake, port 3052'
Stop-Process -Id $upper.Id -Force; $new = Serve $hill $Node 'server.js', '3050'
Check 'a server that ends keeps its line while the pointer is there' (Until 10 { [bool](Find1 'Stopped pier, port 3051') -and [bool](Find1 'Stop hill, port 3050') }); Start-Sleep 1
Check 'the others stay where they were' ((Middle 'Stop lake, port 3052') -eq $spot -and -not (Find1 'Stop pier, port 3051')) "$spot, now $(Middle 'Stop lake, port 3052')"; Picture 'panel-held' | Out-Null
ClickHere; Check 'the click stops the server that was aimed at' ((Until 15 { $lower.HasExited }) -and (Test-Path "$lake/bye.txt")); Start-Sleep 1
$left = $all | Where-Object { Taken $_ }; Check 'and no other' ("$left" -eq "$($all | Where-Object { $_ -notin 3051, 3052 })" -and (Taken 3050) -and (Answers 3102 '[::1]')) "$left"
Check 'its line stays too' (Until 6 { [bool](Find1 'Stopped lake, port 3052') }); ClickHere; Start-Sleep 2; Check 'and a second click there does nothing' (-not (Find1 'Stopping hill') -and (Taken 3050) -and (Answers 3100))
[Win]::SetCursorPos(200, 60) | Out-Null
Check 'the list is tidy again when the pointer leaves' (Until 8 { -not (Find1 'Stopped pier, port 3051') -and -not (Find1 'Stopped lake, port 3052') -and [bool](Find1 'Stop hill, port 3050') }); Start-Sleep 1
Check 'with the new server in its place' ([int]((Middle 'Stop hill, port 3050') -split ' ')[1] -lt [int]((Middle 'Stop bakery-site, port 3100') -split ' ')[1]); Picture 'panel-tidy' | Out-Null
RunCli stop 3050 | Out-Null; Check 'the new server stops' ($Code1 -eq 0 -and $new.WaitForExit(5000))

$before = [Win]::Of(0); Remove-Item "$bakery/asked.txt" -ErrorAction Ignore
Press 'Open bakery-site, port 3100'
Check 'Open shows it in the browser' (Until 40 { (Test-Path "$bakery/asked.txt") -and (Select-String "$bakery/asked.txt" -Pattern 'Mozilla' -Quiet) }) "$(Get-Content "$bakery/asked.txt" -ErrorAction Ignore)"
Start-Sleep 3; Picture 'opened' | Out-Null
foreach ($w in [Win]::Of(0) | Where-Object { $_ -notin $before }) { [uint32]$id = 0; [Win]::GetWindowThreadProcessId($w, [ref]$id) | Out-Null; if ($id -ne $app.Id) { Stop-Process -Id $id -Force -ErrorAction Ignore } }

Press 'Stop bakery-site, port 3100'
Check 'Stop presses Ctrl+C for a server alone in its console' (Until 15 { $gentle.HasExited -and (Test-Path "$bakery/bye.txt") }); Check 'and frees the port' (-not (Taken 3100))
Check 'its line says so' (Until 10 { -not (Find1 'Stop bakery-site, port 3100') -and [bool](Find1 'Stopped bakery-site, port 3100') })
Press 'Stop photo-map, port 3103'
Check 'a server that ignores Ctrl+C runs on' ((Until 20 { [bool](Find1 'Force stop photo-map, port 3103') }) -and (Test-Path "$map/bye.txt") -and -not $stubborn.HasExited); Picture 'force-stop' | Out-Null
Press 'Force stop photo-map, port 3103'; Check 'Force stop ends it' (Until 10 { $stubborn.HasExited -and -not (Taken 3103) })
$child = Get-Process -Id ([int](Get-Content "$fam/child.txt")) -ErrorAction Ignore; $opened = Get-Process -Id ([int](Get-Content "$fam/opened.txt")) -ErrorAction Ignore
Check 'a server with a child and an open Notepad' ($child -and $opened)
$said = RunCli stop 3104; Check 'stops together with its child' ($Code1 -eq 0 -and $said -match '3104 is free' -and (Until 5 { $child.HasExited }) -and -not $famShell.HasExited) $said
Check 'and leaves the Notepad it opened' (-not $opened.HasExited); if ($opened -and -not $opened.HasExited) { $opened.Kill() }

$npm = Get-CimInstance Win32_Process -Filter "ParentProcessId=$($shell.Id)" | Where-Object CommandLine -match 'npm-cli'
$said = RunCli stop 3400; Check 'npm run dev stops' ($Code1 -eq 0 -and (Until 5 { -not (Taken 3400) })) $said
Check 'with npm itself' ($npm -and (Until 5 { -not (Get-Process -Id $npm.ProcessId -ErrorAction Ignore) })) "$($npm.ProcessId)"
Check 'at once, without Ctrl+C, because it shares its console' (-not (Test-Path "$shop/bye.txt"))
Start-Sleep 2; Check 'the shell and the other server in that console go on' (-not $shell.HasExited -and (Answers 3401) -and -not (Test-Path "$other/bye.txt"))
foreach ($x in @(3101, $py), @(3102, $six), @(3106, $small), @(3107, $api)) { $said = RunCli stop $x[0]; Check "port $($x[0]) stops" ($Code1 -eq 0 -and $x[1].WaitForExit(5000)) $said }
Check 'everything unrelated survived' ((Answers 3105) -and (Answers 3401) -and (Taken 3108) -and -not $agent.HasExited -and -not $desk.HasExited)

[Win]::SetCursorPos(200, 60) | Out-Null
Check 'the panel follows' (Until 10 { [bool](Find1 '1 server') -and -not (Find1 'Stopped corner-shop, port 3400') }); Start-Sleep 1; Check 'and stays next to the clock' (AtTheClock); Picture 'panel-one-left' | Out-Null; TrayPicture $app 'tray-one'
Press 'Show the number in the icon'; Start-Sleep 1; TrayPicture $app 'tray-open'
Check 'the setting is saved' ((Get-Content "$($app.Data)/state.json" | ConvertFrom-Json).count -eq $false)
$fold = $ui.FindAll('Descendants', [System.Windows.Automation.Condition]::TrueCondition) | Where-Object { $_.Current.Name -match '^Other ports in use, \d+, shown$' } | Select-Object -First 1
Press $fold.Current.Name; Start-Sleep 1; Check 'the other ports fold away' ((Get-Content "$($app.Data)/state.json" | ConvertFrom-Json).others -eq $false -and (AtTheClock)); Picture 'panel-folded' | Out-Null
[Win]::SetCursorPos(200, 60) | Out-Null; RunCli stop 3401 | Out-Null; Check 'nobody in' (Until 15 { [bool](Find1 'Nobody in') }); Start-Sleep 1; TrayPicture $app 'tray-closed'; Picture 'panel-nobody' | Out-Null
StopApp $app

$app = StartApp 'idle'; Start-Sleep 8; $app.Refresh(); $c = $app.TotalProcessorTime.TotalSeconds; Start-Sleep 30; $app.Refresh(); $c = $app.TotalProcessorTime.TotalSeconds - $c
Check 'it rests while the panel is closed' ($c -lt 0.6) "$c s of processor time in 30 s"; "  --    $c s of processor time in 30 s"; StopApp $app

# The command in a terminal, where it has to find the console itself.
$again = Serve $bakery $Node 'server.js', '3100'; Until 10 { Taken 3100 } | Out-Null
$cli = Resolve-Path "$Root/build/windows/win-x64/Portineria/cli"
Check 'portineria.cmd' ((cmd /c "$cli\portineria.cmd" list | Out-String) -match "3100\tbakery-site")
$t = Serve $cli 'cmd.exe' '/k', 'portineria.cmd list & portineria.cmd stop 3100 & portineria.cmd stop 135' 'Normal'; Start-Sleep 12; Picture 'terminal' | Out-Null
Check 'stop from a terminal' ($again.HasExited -and -not $t.HasExited)
foreach ($p in $script:Servers) { if (-not $p.HasExited) { Stop-Process -Id $p.Id -Force -ErrorAction Ignore } }
LikeAPerson
Finish
