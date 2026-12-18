# Records the newer showcase clips: a job across three apps, and "show me how" drawn on the screen.
# Every window of a clip is put on the same patch of screen and only that patch is recorded, so whichever window
# Apex brings forward is the one in the video. Apex runs as its own copy (APEX_INSTANCE=showcase) with --showmarks,
# which lets a screen recorder see the marks it draws.
# Usage: .\demo\record-clips.ps1 -Id crossapp|guide [-Say "first", "second"] [-Exe dev\apex.exe] [-Model claude-sonnet-5-5]
# Several -Say commands run one after another in the same conversation. The starting files (blank-towers.xlsx,
# blank-towers.pptx, blank-team-sales.xlsx: an empty workbook, a title-only slide, a ten-row sales table) are in showcase\work.
param([Parameter(Mandatory)][string]$Id, [string[]]$Say = @(), [string]$Exe = 'dev\apex.exe', [string]$Model = 'claude-sonnet-5-5', [string[]]$Prep = @(), [int]$Gap = 2500, [int]$Tail = 4000)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent; $work = Join-Path $root 'showcase\work'; $out = Join-Path $root 'showcase\video'
$serve = Join-Path $root 'bench\work\clips'; New-Item -ItemType Directory -Force $out, $serve | Out-Null
$chrome = 'C:\Program Files\Google\Chrome\Application\chrome.exe'; $prof = Join-Path $root 'bench\work\chrome-clips'
Add-Type @'
using System; using System.Runtime.InteropServices; using System.Text;
public static class W {
  [DllImport("user32.dll")] public static extern bool MoveWindow(IntPtr h, int x, int y, int w, int hh, bool r);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
  public delegate bool P(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] static extern bool EnumWindows(P p, IntPtr l);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
  public static IntPtr Find(string part) {
    IntPtr found = IntPtr.Zero;
    EnumWindows((h, l) => { if (!IsWindowVisible(h)) return true; var s = new StringBuilder(300); GetWindowText(h, s, 300);
      if (s.ToString().Contains(part)) { found = h; return false; } return true; }, IntPtr.Zero);
    return found;
  }
  [StructLayout(LayoutKind.Sequential)] public struct R { public int L, T, Rt, B; }
  [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out R r, int s);
  public static R Bounds(IntPtr h) { R r; DwmGetWindowAttribute(h, 9, out r, Marshal.SizeOf(typeof(R))); return r; }
  public static string Title(IntPtr h) { var s = new StringBuilder(300); GetWindowText(h, s, 300); return s.ToString(); }
}
'@
function Page($url) { Start-Process $chrome -ArgumentList "--user-data-dir=`"$prof`" --no-first-run --no-default-browser-check --test-type --host-resolver-rules=`"MAP meta.wikimedia.org 0.0.0.0`" --new-window $url" } # the rule keeps Wikipedia's donation banner out of the shot (--test-type hides Chrome's notice about it)
function Fresh($name) { $src = Join-Path $work "blank-$name"; $dst = Join-Path $work $name; Copy-Item $src $dst -Force; Start-Process $dst }

# open: starts the clip's windows. titles: part of each window's title. pin: the window Apex starts in.
$jobs = @{
  crossapp = @{ hands = 'full'; limit = 600000; size = @(1280, 860)
    open = { Page 'https://en.wikipedia.org/wiki/List_of_tallest_buildings'; Start-Sleep 6; Fresh 'towers.pptx'; Start-Sleep 5; Fresh 'towers.xlsx' }
    titles = @('Google Chrome', 'towers - PowerPoint', 'towers - Excel'); pin = 'Google Chrome'
    say = @('From the Wikipedia page open in Chrome, take the eight tallest buildings in the world with their city and height in metres. Put them in the towers workbook in Excel as a table with bold headers and a bar chart of the heights titled World''s Tallest Buildings, placed beside the table. Then put that chart on the slide in the towers presentation in PowerPoint under the title The World''s Tallest Buildings, sized to fill the slide neatly, and finish with the slide in view.') }
  guide = @{ hands = 'own'; limit = 120000; size = @(1280, 860)
    open = { Fresh 'team-sales.xlsx' }; titles = @('team-sales'); pin = 'team-sales'
    say = @('Show me how to turn this table into a column chart. Open the Insert tab and the column chart menu so I can see every button, then point at each thing I need to click, in order.') }
}
$j = $jobs[$Id]; if (-not $j) { throw "No clip called $Id" }
$says = if ($Say.Count) { $Say } else { $j.say }

foreach ($f in 'cmd.json', 'done.json', 'started') { Remove-Item (Join-Path $serve $f) -ErrorAction SilentlyContinue }
$env:APEX_INSTANCE = 'showcase'
$ff = Start-Process (Join-Path $root $Exe) -ArgumentList '--mute', '--showmarks', '--keeptimings', '--hands', $j.hands, '--model', $Model, '--serve', $serve, '--timings', '1', '--quit' -PassThru
Start-Sleep 4

& $j.open; $h = [IntPtr]::Zero
foreach ($t in $j.titles) {
  $h = [IntPtr]::Zero; for ($i = 0; $i -lt 80 -and $h -eq [IntPtr]::Zero; $i++) { Start-Sleep -Milliseconds 300; $h = [W]::Find($t) }
  if ($h -eq [IntPtr]::Zero) { throw "No window for $t" }
  [W]::ShowWindow($h, 9) | Out-Null; [W]::MoveWindow($h, 60, 40, $j.size[0], $j.size[1], $true) | Out-Null; [W]::SetForegroundWindow($h) | Out-Null; Start-Sleep -Milliseconds 800
}
$h = [W]::Find($j.pin); [W]::SetForegroundWindow($h) | Out-Null
Start-Sleep 3; $title = [W]::Title($h); "window: $title"
$file = Join-Path $out "$Id.mp4"; $r = [W]::Bounds($h); "area: $($r.L),$($r.T) to $($r.Rt),$($r.B)"
# -Prep commands run first and aren't recorded (closing a banner, say).
foreach ($s in $Prep) {
  [IO.File]::WriteAllText((Join-Path $serve 'cmd.json'), (@{ say = $s; window = $title; limit = 60000 } | ConvertTo-Json))
  $done = Join-Path $serve 'done.json'; while (-not (Test-Path $done)) { Start-Sleep -Milliseconds 100 }
  Start-Sleep -Milliseconds 300; "prep: $((Get-Content $done -Raw | ConvertFrom-Json).reply)"; Remove-Item $done, (Join-Path $serve 'started') -ErrorAction SilentlyContinue; Start-Sleep 2
}
$title = [W]::Title($h); $rec = $null; $runs = @(); $n = 0; $sw = $null
foreach ($s in $says) {
  [IO.File]::WriteAllText((Join-Path $serve 'cmd.json'), (@{ say = $s; window = $title; limit = $j.limit; keep = [int]($n -gt 0); instant = [int][bool]$j.instant } | ConvertTo-Json))
  $started = Join-Path $serve 'started'; while (-not (Test-Path $started)) { Start-Sleep -Milliseconds 50 }; Remove-Item $started
  if (-not $rec) {
    $p = New-Object Diagnostics.ProcessStartInfo 'ffmpeg', "-y -loglevel error -f gdigrab -framerate 30 -draw_mouse 1 -offset_x $($r.L) -offset_y $($r.T) -video_size $((($r.Rt - $r.L) -band -2))x$((($r.B - $r.T) -band -2)) -i desktop -c:v libx264 -preset ultrafast -crf 18 -pix_fmt yuv420p `"$file`""
    $p.UseShellExecute = $false; $p.RedirectStandardInput = $true; $p.CreateNoWindow = $true; $rec = [Diagnostics.Process]::Start($p); $sw = [Diagnostics.Stopwatch]::StartNew()
  }
  $at = $sw.ElapsedMilliseconds
  $done = Join-Path $serve 'done.json'; while (-not (Test-Path $done)) { Start-Sleep -Milliseconds 100 }
  Start-Sleep -Milliseconds 300; $d = Get-Content $done -Raw | ConvertFrom-Json; Remove-Item $done
  "$([math]::Round($d.ms / 1000, 1)) s, turns $($d.turns), cost $($d.cost), timed out $($d.timedOut): $($d.reply)"
  $runs += [pscustomobject]@{ say = $s; at = $at; ms = $d.ms; reply = $d.reply; turns = $d.turns; cost = $d.cost; timedOut = $d.timedOut }
  $n++; if ($n -lt $says.Count) { Start-Sleep -Milliseconds $Gap }
}
Start-Sleep -Milliseconds $Tail; $rec.StandardInput.Write('q'); $rec.StandardInput.Close(); $rec.WaitForExit(30000) | Out-Null
[IO.File]::WriteAllText((Join-Path $serve 'cmd.json'), '{"say":"quit"}'); $ff.WaitForExit(15000) | Out-Null
@{ id = $Id; model = $Model; runs = $runs } | ConvertTo-Json -Depth 4 | Set-Content (Join-Path $out "$Id.json") -Encoding utf8
"video: $file"
