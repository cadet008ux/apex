# Records Apex doing one long, many-step job in Excel for the showcase page: a mortgage calculator with a
# 360-month schedule built from formulas, money formatting, frozen headers and a chart.
# Only Excel's window is recorded. Apex runs as a separate copy (APEX_INSTANCE=showcase) in Full control,
# so it doesn't touch a copy of Apex that is already running.
# Usage: .\demo\record-complex.ps1 [-Model claude-sonnet-5-5] [-Id excel-mortgage] [-Workbook mortgage.xlsx] [-Say "..."]
# -Workbook is a file in showcase\work, opened fresh; -Say replaces the mortgage request.
param([string]$Model = 'claude-sonnet-5-5', [string]$Id = 'excel-mortgage', [string]$Workbook = 'mortgage.xlsx', [string]$Say = '')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent; $work = Join-Path $root 'showcase\work'; $out = Join-Path $root 'showcase\video'
$serve = Join-Path $root 'bench\work\complex'; New-Item -ItemType Directory -Force $out, $serve | Out-Null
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
$mortgage = 'Build a mortgage calculator on this sheet for a 350,000 dollar home loan over 30 years at 6.25% interest. Put the inputs in a labeled section at the top and work out the monthly payment with a formula. Below that, make a full payment schedule with columns for payment number, payment, interest, principal and remaining balance for all 360 months, all with formulas. Format the money as dollars, make the headers bold, freeze the panes so the inputs and the schedule''s header row stay in view, and add a line chart of the remaining balance over time, placed to the right of the schedule just below its header row. Widen the columns so every label fits, and finish with the top of the sheet in view.'
$say = if ($Say) { $Say } else { $mortgage }

foreach ($f in 'cmd.json', 'done.json', 'started') { Remove-Item (Join-Path $serve $f) -ErrorAction SilentlyContinue }
$env:APEX_INSTANCE = 'showcase'
$ff = Start-Process (Join-Path $root 'apex.exe') -ArgumentList '--mute', '--keeptimings', '--hands', 'full', '--model', $Model, '--serve', $serve, '--timings', '1', '--quit' -PassThru
Start-Sleep 4

Start-Process (Join-Path $work $Workbook); $h = [IntPtr]::Zero; $name = [IO.Path]::GetFileNameWithoutExtension($Workbook)
for ($i = 0; $i -lt 80 -and $h -eq [IntPtr]::Zero; $i++) { Start-Sleep -Milliseconds 300; $h = [W]::Find($name) }
if ($h -eq [IntPtr]::Zero) { throw 'Excel did not open' }
[W]::ShowWindow($h, 9) | Out-Null; [W]::MoveWindow($h, 60, 40, 1280, 860, $true) | Out-Null; [W]::SetForegroundWindow($h) | Out-Null
Start-Sleep 3; $title = [W]::Title($h); "window: $title"
$file = Join-Path $out "$Id.mp4"; $r = [W]::Bounds($h); "area: $($r.L),$($r.T) to $($r.Rt),$($r.B)"
[IO.File]::WriteAllText((Join-Path $serve 'cmd.json'), (@{ say = $say; window = $title; limit = 900000 } | ConvertTo-Json))
$started = Join-Path $serve 'started'; while (-not (Test-Path $started)) { Start-Sleep -Milliseconds 50 }; Remove-Item $started
$p = New-Object Diagnostics.ProcessStartInfo 'ffmpeg', "-y -loglevel error -f gdigrab -framerate 30 -draw_mouse 1 -offset_x $($r.L) -offset_y $($r.T) -video_size $((($r.Rt - $r.L) -band -2))x$((($r.B - $r.T) -band -2)) -i desktop -c:v libx264 -preset ultrafast -crf 18 -pix_fmt yuv420p `"$file`""
$p.UseShellExecute = $false; $p.RedirectStandardInput = $true; $p.CreateNoWindow = $true; $rec = [Diagnostics.Process]::Start($p)
$done = Join-Path $serve 'done.json'; while (-not (Test-Path $done)) { Start-Sleep -Milliseconds 200 }
Start-Sleep 3; $rec.StandardInput.Write('q'); $rec.StandardInput.Close(); $rec.WaitForExit(30000) | Out-Null
$d = Get-Content $done -Raw | ConvertFrom-Json; Remove-Item $done
[IO.File]::WriteAllText((Join-Path $serve 'cmd.json'), '{"say":"quit"}'); $ff.WaitForExit(15000) | Out-Null
"$([math]::Round($d.ms / 1000, 1)) s, turns $($d.turns), cost $($d.cost), timed out $($d.timedOut)"
"reply: $($d.reply)"
@{ id = $Id; say = $say; reply = $d.reply; ms = $d.ms; turns = $d.turns; cost = $d.cost; timedOut = $d.timedOut; model = $Model } | ConvertTo-Json | Set-Content (Join-Path $out "$Id.json") -Encoding utf8
"video: $file"
