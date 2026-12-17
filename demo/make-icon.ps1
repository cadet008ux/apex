# Draws apex.ico: the red Apex peak on a black rounded tile (the website's mark), at the sizes Windows uses.
# Also writes large PNG copies for the README and the website. Run it again after changing the design.
Add-Type -AssemblyName System.Drawing
$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
function Draw-Mark([int]$S) {
  $b = New-Object Drawing.Bitmap $S, $S; $g = [Drawing.Graphics]::FromImage($b)
  $g.SmoothingMode = 'AntiAlias'; $g.PixelOffsetMode = 'HighQuality'
  # The tile: black, with a faint lighter edge at the top so it reads on dark taskbars too.
  $k = $S / 32.0; $r = [Math]::Max(2, 7 * $k); $d = 2 * $r; $e = $S - 1
  $tile = New-Object Drawing.Drawing2D.GraphicsPath
  $tile.AddArc(0, 0, $d, $d, 180, 90); $tile.AddArc($e - $d, 0, $d, $d, 270, 90); $tile.AddArc($e - $d, $e - $d, $d, $d, 0, 90); $tile.AddArc(0, $e - $d, $d, $d, 90, 90); $tile.CloseFigure()
  $bg = New-Object Drawing.Drawing2D.LinearGradientBrush (New-Object Drawing.PointF 0, 0), (New-Object Drawing.PointF 0, $S), ([Drawing.ColorTranslator]::FromHtml('#1E1E23')), ([Drawing.ColorTranslator]::FromHtml('#0B0B0D'))
  $g.FillPath($bg, $tile)
  if ($S -ge 32) { $g.DrawPath((New-Object Drawing.Pen ([Drawing.ColorTranslator]::FromHtml('#2A2A30')), ([Math]::Max(1, $k))), $tile) }
  # The peak: the same shape as the website's logo (a 32-unit box), with a light-to-deep red fall.
  $pts = @(@(16, 4.5), @(28.5, 27.5), @(22, 27.5), @(16, 16.8), @(10, 27.5), @(3.5, 27.5)) | ForEach-Object { New-Object Drawing.PointF ($_[0] * $k), ($_[1] * $k) }
  $red = New-Object Drawing.Drawing2D.LinearGradientBrush (New-Object Drawing.PointF 0, (4 * $k)), (New-Object Drawing.PointF 0, (28 * $k)), ([Drawing.ColorTranslator]::FromHtml('#FF3B45')), ([Drawing.ColorTranslator]::FromHtml('#C8141F'))
  $g.FillPolygon($red, [Drawing.PointF[]]$pts)
  $g.Dispose(); $b
}
$pngs = foreach ($S in $sizes) { $b = Draw-Mark $S; $ms = New-Object IO.MemoryStream; $b.Save($ms, [Drawing.Imaging.ImageFormat]::Png); $b.Dispose(); ,$ms.ToArray() }
$out = New-Object IO.MemoryStream; $w = New-Object IO.BinaryWriter $out
$w.Write([UInt16]0); $w.Write([UInt16]1); $w.Write([UInt16]$sizes.Count); $off = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) { $s = $sizes[$i]; $d = $pngs[$i]; $w.Write([byte]($s % 256)); $w.Write([byte]($s % 256)); $w.Write([byte]0); $w.Write([byte]0); $w.Write([UInt16]1); $w.Write([UInt16]32); $w.Write([UInt32]$d.Length); $w.Write([UInt32]$off); $off += $d.Length }
foreach ($d in $pngs) { $w.Write($d) }
[IO.File]::WriteAllBytes((Join-Path $PSScriptRoot '..\src\apex.ico'), $out.ToArray())
# Large copies for the README and the website.
[IO.File]::WriteAllBytes((Join-Path $PSScriptRoot '..\docs\media\icon.png'), $pngs[-1])
[IO.File]::WriteAllBytes((Join-Path $PSScriptRoot '..\showcase\img\apex-icon.png'), $pngs[-1])
"apex.ico written"
