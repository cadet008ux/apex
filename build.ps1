# Builds apex.exe with the C# compiler that ships with Windows. Nothing to install.
# -Out puts it somewhere else, such as while apex.exe is running.
param([string]$Out = "$PSScriptRoot\apex.exe")
$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force (Split-Path $Out) | Out-Null
$fw = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$refs = 'System.dll','System.Core.dll','System.Drawing.dll','System.Windows.Forms.dll','System.Web.Extensions.dll','System.Security.dll','System.Xaml.dll','Microsoft.CSharp.dll','System.IO.Compression.dll','System.IO.Compression.FileSystem.dll',
        'WPF\System.Speech.dll','WPF\WindowsBase.dll','WPF\PresentationCore.dll','WPF\PresentationFramework.dll','WPF\UIAutomationClient.dll','WPF\UIAutomationTypes.dll' |
        ForEach-Object { "/r:$fw\$_" }
# Windows' own OCR (Windows.Media.Ocr), through its metadata files.
$wm = 'C:\Windows\System32\WinMetadata'
$refs += 'System.Runtime.dll','System.Runtime.WindowsRuntime.dll' | ForEach-Object { "/r:$fw\$_" }
$refs += 'Foundation','Media','Graphics','Storage','Globalization' | ForEach-Object { "/r:$wm\Windows.$_.winmd" }
& "$fw\csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ "/out:$Out" "/win32manifest:$PSScriptRoot\src\app.manifest" "/win32icon:$PSScriptRoot\src\apex.ico" $refs "$PSScriptRoot\src\*.cs"
if ($LASTEXITCODE -ne 0) { exit 1 }
"Built $Out"

