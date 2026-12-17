Add-Type -AssemblyName System.Windows.Forms
$f = New-Object Windows.Forms.Form; $f.Text = 'Apex hands test'; $f.Width = 420; $f.Height = 460; $f.StartPosition = 'Manual'; $f.Left = 200; $f.Top = 150
$count = New-Object Windows.Forms.Label; $count.Text = 'Count 0'; $count.Left = 20; $count.Top = 20; $count.Width = 120
$btn = New-Object Windows.Forms.Button; $btn.Text = 'Add one'; $btn.Left = 150; $btn.Top = 15; $btn.Width = 100
$script:n = 0; $btn.Add_Click({ $script:n++; $count.Text = "Count $script:n" })
$chk = New-Object Windows.Forms.CheckBox; $chk.Text = 'Night mode'; $chk.Left = 20; $chk.Top = 55; $chk.Width = 150
$name = New-Object Windows.Forms.TextBox; $name.AccessibleName = 'Your name'; $name.Left = 20; $name.Top = 90; $name.Width = 360
$notes = New-Object Windows.Forms.TextBox; $notes.AccessibleName = 'Notes'; $notes.Multiline = $true; $notes.Left = 20; $notes.Top = 125; $notes.Width = 360; $notes.Height = 80
$list = New-Object Windows.Forms.ListBox; $list.AccessibleName = 'Fruit'; $list.Left = 20; $list.Top = 220; $list.Width = 360; $list.Height = 120
'Apple','Banana','Cherry','Date','Elderberry','Fig','Grape','Honeydew','Kiwi','Lemon','Mango','Nectarine','Orange','Papaya' | % { [void]$list.Items.Add($_) }
$f.Controls.AddRange(@($count, $btn, $chk, $name, $notes, $list))
$t = New-Object Windows.Forms.Timer; $t.Interval = 300000; $t.Add_Tick({ $f.Close() }); $t.Start()   # closes itself after five minutes
[void]$f.ShowDialog()
