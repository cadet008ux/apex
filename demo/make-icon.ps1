# Draws apex.ico: an amber orb with a microphone, at the sizes Windows uses. Run it again after changing the design.
Add-Type -AssemblyName System.Drawing
$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
$pngs = foreach ($S in $sizes) {
  $b = New-Object Drawing.Bitmap $S, $S; $g = [Drawing.Graphics]::FromImage($b)
  $g.SmoothingMode = 'AntiAlias'; $g.PixelOffsetMode = 'HighQuality'
  $m = [Math]::Max(0.5, $S / 32.0); $r = New-Object Drawing.RectangleF $m, $m, ($S - 2 * $m), ($S - 2 * $m)
  $path = New-Object Drawing.Drawing2D.GraphicsPath; $path.AddEllipse($r)
  $br = New-Object Drawing.Drawing2D.PathGradientBrush $path
  $br.CenterPoint = New-Object Drawing.PointF ($S * 0.36), ($S * 0.30)
  $br.CenterColor = [Drawing.ColorTranslator]::FromHtml('#F6D58A'); $br.SurroundColors = @([Drawing.ColorTranslator]::FromHtml('#B07A1C'))
  $blend = New-Object Drawing.Drawing2D.ColorBlend 3
  $blend.Colors = @([Drawing.ColorTranslator]::FromHtml('#A8761F'), [Drawing.ColorTranslator]::FromHtml('#E3B04B'), [Drawing.ColorTranslator]::FromHtml('#F6D58A')); $blend.Positions = @(0.0, 0.5, 1.0)
  $br.InterpolationColors = $blend; $g.FillPath($br, $path)
  # The microphone, centred: a 12 x 18 glyph scaled to about 58% of the orb's height.
  $k = $S * 0.58 / 18.0; $ox = ($S - 12 * $k) / 2; $oy = ($S - 18 * $k) / 2
  $ink = [Drawing.ColorTranslator]::FromHtml('#24211E')
  $pen = New-Object Drawing.Pen $ink, ([Math]::Max(1.2, 1.9 * $k)); $pen.StartCap = 'Round'; $pen.EndCap = 'Round'
  $cap = New-Object Drawing.Drawing2D.GraphicsPath
  $cap.AddArc(($ox + 3 * $k), $oy, (6 * $k), (6 * $k), 180, 180); $cap.AddArc(($ox + 3 * $k), ($oy + 5 * $k), (6 * $k), (6 * $k), 0, 180); $cap.CloseFigure()
  $g.FillPath((New-Object Drawing.SolidBrush $ink), $cap)
  $g.DrawArc($pen, $ox, ($oy + 2 * $k), (12 * $k), (12 * $k), 0, 180)
  $g.DrawLine($pen, ($ox + 6 * $k), ($oy + 14 * $k), ($ox + 6 * $k), ($oy + 18 * $k))
  $g.Dispose(); $ms = New-Object IO.MemoryStream; $b.Save($ms, [Drawing.Imaging.ImageFormat]::Png); $b.Dispose(); ,$ms.ToArray()
}
$out = New-Object IO.MemoryStream; $w = New-Object IO.BinaryWriter $out
$w.Write([UInt16]0); $w.Write([UInt16]1); $w.Write([UInt16]$sizes.Count); $off = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) { $s = $sizes[$i]; $d = $pngs[$i]; $w.Write([byte]($s % 256)); $w.Write([byte]($s % 256)); $w.Write([byte]0); $w.Write([byte]0); $w.Write([UInt16]1); $w.Write([UInt16]32); $w.Write([UInt32]$d.Length); $w.Write([UInt32]$off); $off += $d.Length }
foreach ($d in $pngs) { $w.Write($d) }
[IO.File]::WriteAllBytes((Join-Path $PSScriptRoot '..\src\apex.ico'), $out.ToArray())
# A large copy for the website.
[IO.File]::WriteAllBytes((Join-Path $PSScriptRoot '..\showcase\img\apex-icon.png'), $pngs[-1])
"apex.ico written"
