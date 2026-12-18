# Real-app check: drives the dev copy of Apex (started with --serve bench\work) through tasks in Calculator, File Explorer
# and Chrome on live sites, and checks each result. Usage: realapps.ps1 [-Flags "--nofast --nofar"] [-Label name]
param([string]$Flags = "", [string]$Label = "now", [string]$Only = "")
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent; $work = Join-Path $PSScriptRoot 'work'; New-Item -ItemType Directory -Force $work | Out-Null
$dir = Join-Path $env:TEMP 'apex-real-test'; if (Test-Path $dir) { Remove-Item $dir -Recurse -Force }
New-Item -ItemType Directory -Force $dir | Out-Null
1..45 | ForEach-Object { Set-Content (Join-Path $dir ("note-{0:d2}.txt" -f $_)) "note $_" }
$chrome = 'C:\Program Files\Google\Chrome\Application\chrome.exe'; $prof = Join-Path $work 'chrome-real'
Remove-Item (Join-Path $work 'cmd.json'), (Join-Path $work 'done.json') -ErrorAction SilentlyContinue
$env:APEX_INSTANCE = 'dev'
Start-Process (Join-Path $root 'dev\apex.exe') -ArgumentList ($Flags + ' --mute --serve bench\work --quit') -WorkingDirectory $root
Start-Sleep 6

function Say($text, $window) {
    $u = New-Object System.Text.UTF8Encoding($false)
    [IO.File]::WriteAllText((Join-Path $work 'cmd.json'), (@{ say = $text; window = $window; limit = 150000 } | ConvertTo-Json -Compress), $u)
    $done = Join-Path $work 'done.json'; $sw = [Diagnostics.Stopwatch]::StartNew()
    while (-not (Test-Path $done) -and $sw.Elapsed.TotalSeconds -lt 200) { Start-Sleep -Milliseconds 200 }
    if (-not (Test-Path $done)) { return $null }
    Start-Sleep -Milliseconds 150; $d = Get-Content $done -Raw | ConvertFrom-Json; Remove-Item $done; return $d
}
Add-Type @"
using System; using System.Text; using System.Collections.Generic; using System.Runtime.InteropServices;
public static class Tops { delegate bool P(IntPtr h, IntPtr l); [DllImport("user32.dll")] static extern bool EnumWindows(P p, IntPtr l); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n); [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  public static string[] All() { var l = new List<string>(); EnumWindows(delegate(IntPtr h, IntPtr p) { if (IsWindowVisible(h)) { var s = new StringBuilder(300); GetWindowText(h, s, 300); if (s.Length > 0) l.Add(s.ToString()); } return true; }, IntPtr.Zero); return l.ToArray(); } }
"@
function Titles { [Tops]::All() }
$results = @()
function Task($name, $text, $window, [scriptblock]$check) {
    if ($Only -and $name -notlike $Only) { return }
    $d = Say $text $window; Start-Sleep -Milliseconds 800
    $ok = $false; if ($d) { try { $ok = [bool](& $check $d) } catch { $ok = $false } }
    $reply = if ($d) { [string]$d.reply } else { '(no answer in time)' }; if ($reply.Length -gt 90) { $reply = $reply.Substring(0, 90) }
    $script:results += [pscustomobject]@{ run = $Label; task = $name; ok = $ok; s = if ($d) { [math]::Round($d.ms / 1000, 1) } else { -1 }; turns = if ($d) { $d.turns } else { 0 }; cost = if ($d) { [math]::Round($d.cost, 4) } else { 0 }; reply = $reply }
    "{0} {1,-22} {2,5}s turns={3,-2} `${4:n4}  {5}" -f $(if ($ok) { 'PASS' } else { 'FAIL' }), $name, $script:results[-1].s, $script:results[-1].turns, $script:results[-1].cost, $reply
}

# ---- Calculator
$hadCalc = [bool](Get-Process CalculatorApp -ErrorAction SilentlyContinue)
Start-Process calc.exe; Start-Sleep 3
Task 'calc multiply' 'What is 37 times 48? Work it out in Calculator and tell me the answer.' 'Calculator' { param($d) $d.reply -match '1,?776' }
Task 'calc clear' 'Clear the calculator.' 'Calculator' { param($d) $d.reply.Length -gt 0 }
if (-not $hadCalc) { Get-Process CalculatorApp -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue }

# ---- File Explorer, in a folder of 45 test files
Start-Process explorer.exe $dir; Start-Sleep 4
Task 'explorer new folder' 'Make a new folder here called Reports.' 'apex-real-test' { Test-Path (Join-Path $dir 'Reports') }
Task 'explorer rename' 'Rename note-03.txt to first-draft.txt.' 'apex-real-test' { (Test-Path (Join-Path $dir 'first-draft.txt')) -and -not (Test-Path (Join-Path $dir 'note-03.txt')) }
Task 'explorer far rename' 'Rename note-41.txt to last-draft.txt.' 'apex-real-test' { (Test-Path (Join-Path $dir 'last-draft.txt')) -and -not (Test-Path (Join-Path $dir 'note-41.txt')) }
Task 'explorer count' 'How many items are in this folder?' 'apex-real-test' { param($d) $d.reply -match '\b46\b' }
try { (New-Object -ComObject Shell.Application).Windows() | Where-Object { $_.LocationURL -like '*apex-real-test*' } | ForEach-Object { $_.Quit() } } catch { }

# ---- Chrome on live sites (its own empty profile)
function Page($url) { Start-Process $chrome -ArgumentList "--user-data-dir=`"$prof`" --no-first-run --no-default-browser-check --window-size=1100,800 --new-window $url"; Start-Sleep 7 }
Page 'https://en.wikipedia.org/wiki/Main_Page'
Task 'wikipedia search' 'Using the search box on this page, search Wikipedia for Alan Turing and tell me the year he was born.' 'Google Chrome' { param($d) $d.reply -match '1912' }
Task 'wikipedia far link' 'On this page, click the link to the article on the Turing test.' 'Google Chrome' { $hit = $false; 1..25 | ForEach-Object { if (-not $hit) { $hit = [bool]((Titles) -like 'Turing test - Wikipedia - Google Chrome*'); if (-not $hit) { Start-Sleep -Milliseconds 300 } } }; $hit }
Get-CimInstance Win32_Process -Filter "Name='chrome.exe'" | Where-Object { $_.CommandLine -like '*chrome-real*' } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }; Start-Sleep 2
Page 'https://httpbin.org/forms/post'
Task 'web form' 'Fill in this pizza order: customer name Sam Test, telephone 555 0100, size large, toppings bacon and mushroom, delivery time 18:30, and submit it.' 'Google Chrome' { param($d)
    $hit = $false; 1..20 | ForEach-Object { if (-not $hit) { $hit = [bool]((Titles) -like '*httpbin.org/post*'); if (-not $hit) { Start-Sleep -Milliseconds 300 } } }; $hit }
Get-CimInstance Win32_Process -Filter "Name='chrome.exe'" | Where-Object { $_.CommandLine -like '*chrome-real*' } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }

Say 'quit' '' | Out-Null
$out = Join-Path $PSScriptRoot ("real-" + $Label + ".json"); $results | ConvertTo-Json | Set-Content $out
"{0}: {1}/{2} passed, {3:n1} s in all, `${4:n3}, {5} turns" -f $Label, ($results | Where-Object ok).Count, $results.Count, ($results | Measure-Object s -Sum).Sum, ($results | Measure-Object cost -Sum).Sum, ($results | Measure-Object turns -Sum).Sum
