# Records Apex doing everyday jobs in real Windows apps, for the showcase page.
# Each clip records only the app's own window, so nothing else on screen is captured.
# Apex runs in its benchmark mode (--serve): a fresh conversation per job, Unrestricted, Vision Steps.
# Usage: .\demo\showcase-record.ps1 [-Only calculator,word,...]
param([string[]]$Only = @())
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent; $work = Join-Path $root 'showcase\work'; $out = Join-Path $root 'showcase\video'
$serve = Join-Path $root 'bench\work'; New-Item -ItemType Directory -Force $out, $serve | Out-Null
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
  public static R Bounds(IntPtr h) { R r; DwmGetWindowAttribute(h, 9, out r, Marshal.SizeOf(typeof(R))); return r; } // the visible frame, without the invisible resize border
  public static string Title(IntPtr h) { var s = new StringBuilder(300); GetWindowText(h, s, 300); return s.ToString(); }
}
'@

$jobs = @(
  @{ id = 'calculator'; title = 'Calculator'; open = { Start-Process 'calculator:' }; size = @(420, 640)
     say = "What's a 20% tip on 86 dollars 40? Work it out in the calculator, then tell me the total with the tip." },
  @{ id = 'word'; title = 'barbecue-invite'; open = { Start-Process (Join-Path $work 'barbecue-invite.docx') }; size = @(1200, 820)
     say = 'Make this a one-page flyer for a neighborhood bake sale this Saturday from 9 to noon at the community center: a big bold centered title, a line with when and where, a bulleted list of six things for sale with prices, and a friendly closing line.' },
  @{ id = 'excel'; title = 'monthly-budget'; open = { Start-Process (Join-Path $work 'monthly-budget.xlsx') }; size = @(1200, 820)
     say = 'Make a monthly budget here: rent 1200, groceries 450, transport 160, utilities 140 and fun 200. Add a total row with a formula, show the amounts as dollars, make the header bold, and add a pie chart of the spending.' },
  @{ id = 'explorer'; title = 'showcase-files'; open = { Start-Process explorer.exe (Join-Path $work 'showcase-files') }; size = @(1100, 720)
     say = 'Tidy up this folder: put the pictures in a new Pictures folder, the spreadsheets in a Spreadsheets folder and the text notes in a Notes folder.' },
  @{ id = 'powerpoint'; title = 'sleep-talk'; open = { Start-Process (Join-Path $work 'sleep-talk.pptx') }; size = @(1200, 820)
     say = 'Make a three-slide presentation on why sleep matters: a title slide, then two slides with a heading and three short bullet points each.' }
)
if ($Only.Count) { $jobs = $jobs | Where-Object { $Only -contains $_.id } }

Get-Process apex -ErrorAction SilentlyContinue | Stop-Process -Force
foreach ($f in 'cmd.json', 'done.json', 'started') { Remove-Item (Join-Path $serve $f) -ErrorAction SilentlyContinue }
$ff = Start-Process (Join-Path $root 'apex.exe') -ArgumentList '--mute', '--serve', $serve, '--quit' -PassThru
Start-Sleep 3
$meta = @()
foreach ($j in $jobs) {
  "== $($j.id)"
  & $j.open; $h = [IntPtr]::Zero
  for ($i = 0; $i -lt 60 -and $h -eq [IntPtr]::Zero; $i++) { Start-Sleep -Milliseconds 300; $h = [W]::Find($j.title) }
  if ($h -eq [IntPtr]::Zero) { "   no window"; continue }
  [W]::ShowWindow($h, 9) | Out-Null; [W]::MoveWindow($h, 60, 40, $j.size[0], $j.size[1], $true) | Out-Null; [W]::SetForegroundWindow($h) | Out-Null
  Start-Sleep 2; $title = [W]::Title($h); "   window: $title"
  $file = Join-Path $out "$($j.id).mp4"; $r = [W]::Bounds($h); "   area: $($r.L),$($r.T) to $($r.Rt),$($r.B)"
  ([IO.File]::WriteAllText((Join-Path $serve 'cmd.json'), (@{ say = $j.say; window = $title; limit = 240000 } | ConvertTo-Json)))
  $started = Join-Path $serve 'started'; while (-not (Test-Path $started)) { Start-Sleep -Milliseconds 50 }; Remove-Item $started
  $p = New-Object Diagnostics.ProcessStartInfo 'ffmpeg', "-y -loglevel error -f gdigrab -framerate 30 -draw_mouse 1 -offset_x $($r.L) -offset_y $($r.T) -video_size $((($r.Rt - $r.L) -band -2))x$((($r.B - $r.T) -band -2)) -i desktop -c:v libx264 -preset ultrafast -crf 18 -pix_fmt yuv420p `"$file`""
  $p.UseShellExecute = $false; $p.RedirectStandardInput = $true; $p.CreateNoWindow = $true; $rec = [Diagnostics.Process]::Start($p)
  $done = Join-Path $serve 'done.json'; while (-not (Test-Path $done)) { Start-Sleep -Milliseconds 200 }
  Start-Sleep 2; $rec.StandardInput.Write('q'); $rec.StandardInput.Close(); $rec.WaitForExit(30000) | Out-Null
  Start-Sleep -Milliseconds 200; $d = Get-Content $done -Raw | ConvertFrom-Json; Remove-Item $done
  "   $([math]::Round($d.ms / 1000, 1)) s, turns $($d.turns), borrowed $($d.borrowed): $($d.reply)"
  $meta += [pscustomobject]@{ id = $j.id; say = $j.say; reply = $d.reply; ms = $d.ms; turns = $d.turns; borrowed = $d.borrowed; timedOut = $d.timedOut }
}
([IO.File]::WriteAllText((Join-Path $serve 'cmd.json'), '{"say":"quit"}'))
$ff.WaitForExit(10000) | Out-Null
$cj = Join-Path $out 'clips.json'; $old = if (Test-Path $cj) { @(Get-Content $cj -Raw | ConvertFrom-Json) } else { @() }
@($old | Where-Object { $meta.id -notcontains $_.id }) + $meta | ConvertTo-Json | Set-Content $cj -Encoding utf8
"Saved to $out"
