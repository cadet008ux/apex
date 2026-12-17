# Records Apex solving the sudoku in sudoku.html, with the model picked in Apex (Claude, or an API-key model).
# Optional: -Model claude-opus-5-5 (or another id) to use a different one for this run.
param([string]$Model = '')
# Run it with the PC unlocked and nothing important on screen. Esc twice stops Apex; the recording then ends too.
# Output: demo\sudoku-full.mp4 (everything) and demo\sudoku-short.mp4 (still stretches cut out).
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent; $demo = $PSScriptRoot
$full = Join-Path $demo 'sudoku-full.mp4'; $short = Join-Path $demo 'sudoku-short.mp4'
$log = Join-Path $env:LOCALAPPDATA 'Apex\log.txt'

Get-Process apex -ErrorAction SilentlyContinue | Stop-Process -Force   # one Apex at a time

"Opening the puzzle..."
$edge = @("${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe", "$env:ProgramFiles\Microsoft\Edge\Application\msedge.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
$page = 'file:///' + ((Join-Path $demo 'sudoku.html') -replace '\\', '/')
Start-Process $edge "--app=$page --start-maximized --new-window"
Start-Sleep 4

"Recording..."
$ff = New-Object Diagnostics.ProcessStartInfo 'ffmpeg', "-y -loglevel error -f gdigrab -framerate 30 -draw_mouse 1 -i desktop -c:v libx264 -preset ultrafast -crf 22 -pix_fmt yuv420p `"$full`""
$ff.UseShellExecute = $false; $ff.RedirectStandardInput = $true; $ff.CreateNoWindow = $true
$rec = [Diagnostics.Process]::Start($ff)
Start-Sleep 2

$say = 'Solve the sudoku puzzle in the window on screen. Work out the answer, then fill in every empty square in one go, and check it says Solved.'
$pick = if ($Model) { "--model $Model " } else { '' }
$app = Start-Process (Join-Path $root 'apex.exe') -ArgumentList "--recordable $pick--perm Free --say `"$say`" --quit" -PassThru
$app.WaitForExit(20 * 60 * 1000) | Out-Null       # up to 20 minutes
if (-not $app.HasExited) { $app.Kill() }
Start-Sleep 3

$rec.StandardInput.Write('q'); $rec.StandardInput.Close(); $rec.WaitForExit(30000) | Out-Null
"Making the short version..."
& ffmpeg -y -loglevel error -i $full -vf "mpdecimate=hi=6400:lo=2048:frac=0.5,setpts=N/30/TB" -r 30 -c:v libx264 -preset fast -crf 22 -pix_fmt yuv420p $short
""
(Get-Content $log | Select-String 'TEST reply|turn ') -join "`n"
"Saved $full and $short"
