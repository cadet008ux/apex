# Window helpers for the desktop benchmark. Find: prints the full title of the first visible window whose title
# contains -Title (nothing if none). CloseFolders: closes File Explorer windows showing a folder under -Root.
# QuitOffice: quits Word, Excel and PowerPoint without saving.
# Pptx: makes a PowerPoint file with the given slides through PowerPoint itself, then quits it.
param([string]$Do, [string]$Title, [string]$Root, [string]$File, [string]$Slides)
if ($Do -eq 'Find') {
  Add-Type @'
using System; using System.Text; using System.Runtime.InteropServices;
public static class W {
  public delegate bool P(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] static extern bool EnumWindows(P p, IntPtr l);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
  public static string Find(string part) { string found = null;
    EnumWindows((h, l) => { if (!IsWindowVisible(h)) return true; var s = new StringBuilder(400); GetWindowText(h, s, 400);
      if (s.ToString().IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0) { found = s.ToString(); return false; } return true; }, IntPtr.Zero);
    return found; }
}
'@
  $t = [W]::Find($Title); if ($t) { $t }
}
elseif ($Do -eq 'QuitOffice') {
  # quit Word, Excel and PowerPoint without saving, so the next start doesn't reopen 'recovered' documents
  foreach ($n in 'Word.Application', 'Excel.Application', 'PowerPoint.Application') {
    try { $app = [Runtime.InteropServices.Marshal]::GetActiveObject($n) } catch { continue }
    try { if ($n -eq 'Word.Application') { $app.Quit(0) } else { if ($n -eq 'Excel.Application') { $app.DisplayAlerts = $false; foreach ($b in @($app.Workbooks)) { $b.Close($false) } } else { foreach ($p in @($app.Presentations)) { $p.Saved = $true; $p.Close() } }; $app.Quit() } } catch { }
  }
}
elseif ($Do -eq 'CloseFolders') {
  $root = (Resolve-Path $Root).Path.TrimEnd('\')
  (New-Object -ComObject Shell.Application).Windows() | Where-Object { $_.FullName -like '*explorer.exe' -and $_.Document -and $_.Document.Folder.Self.Path -like "$root*" } | ForEach-Object { $_.Quit() }
}
elseif ($Do -eq 'Pptx') {
  $app = New-Object -ComObject PowerPoint.Application
  $pres = $app.Presentations.Add(0)
  $list = if ($Slides) { $Slides | ConvertFrom-Json } else { @() }
  $i = 1
  foreach ($s in $list) {
    $layout = if ($i -eq 1) { 1 } else { 2 }  # title slide, then title and content
    $slide = $pres.Slides.Add($i, $layout)
    $slide.Shapes.Item(1).TextFrame.TextRange.Text = $s[0]
    if ($s.Count -gt 1) { $slide.Shapes.Item(2).TextFrame.TextRange.Text = ($s[1] -replace '\|', "`r") }
    $i++
  }
  $pres.SaveAs($File); $pres.Close(); $app.Quit()
  [Runtime.InteropServices.Marshal]::ReleaseComObject($pres) | Out-Null; [Runtime.InteropServices.Marshal]::ReleaseComObject($app) | Out-Null
}
