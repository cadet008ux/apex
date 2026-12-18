# Turns a raw recording in showcase\video into what the site and the README use:
#   showcase\video\web\<id>.mp4 and .jpg (real speed, for the site) and docs\media\<id>.gif (sped up, for the README).
# -Patch copies one piece of the frame over another, "fromX:fromY:w:h:toX:toY": used to paint empty title bar over
# the account badge in an Office window, whatever colour the title bar is.
# -Poster is the second the still is taken from (default: one second before the end). -Speed and -Width shape the GIF.
# Usage: .\demo\encode-clips.ps1 -Id guide -Patch "1014:6:50:38:1074:6" -Speed 1
param([Parameter(Mandatory)][string]$Id, [string]$Patch = '', [double]$Start = 0, [double]$End = 0, [double]$Poster = -1, [double]$Speed = 8, [int]$Width = 720, [int]$Fps = 12, [double]$Hold = 2.5, [int]$Colors = 128, [switch]$NoGif)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent; $src = Join-Path $root "showcase\video\$Id.mp4"; $web = Join-Path $root 'showcase\video\web'; $media = Join-Path $root 'docs\media'
New-Item -ItemType Directory -Force $web, $media | Out-Null
$len = [double](ffprobe -v error -show_entries format=duration -of csv=p=0 $src); if ($End -le 0) { $End = $len }
$pre = '[0:v]null[v0]'
if ($Patch) { $p = $Patch.Split(':'); $pre = "[0:v]split[m][c];[c]crop=$($p[2]):$($p[3]):$($p[0]):$($p[1])[p];[m][p]overlay=$($p[4]):$($p[5])[v0]" }
ffmpeg -y -loglevel error -ss $Start -to $End -i $src -filter_complex "$pre;[v0]format=yuv420p[o]" -map '[o]' -c:v libx264 -preset slow -crf 26 -movflags +faststart -an (Join-Path $web "$Id.mp4")
if ($Poster -lt 0) { $Poster = $End - 1 }
ffmpeg -y -loglevel error -ss $Poster -i $src -filter_complex "$pre;[v0]scale=1266:-2[o]" -map '[o]' -frames:v 1 -q:v 4 (Join-Path $web "$Id.jpg")
if (-not $NoGif) {
  # the GIF holds its last frame for a moment so the result can be read before it loops
  $vf = "$pre;[v0]setpts=PTS/$Speed,fps=$Fps,scale=${Width}:-1:flags=lanczos,tpad=stop_mode=clone:stop_duration=$Hold,split[a][b];[a]palettegen=max_colors=${Colors}:stats_mode=diff[pal];[b][pal]paletteuse=dither=bayer:bayer_scale=4:diff_mode=rectangle[o]"
  ffmpeg -y -loglevel error -ss $Start -to $End -i $src -filter_complex $vf -map '[o]' (Join-Path $media "$Id.gif")
}
Get-Item (Join-Path $web "$Id.mp4"), (Join-Path $web "$Id.jpg"), (Join-Path $media "$Id.gif") -ErrorAction SilentlyContinue | ForEach-Object { '{0}  {1:n0} KB' -f $_.Name, ($_.Length / 1kb) }
