# Builds dist\XPerienceME.exe with the C# 3 compiler that ships with .NET 3.5, targeting .NET 2.0 (what Windows XP can run).
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$csc = "$env:SystemRoot\Microsoft.NET\Framework\v3.5\csc.exe"
if (-not (Test-Path $csc)) { throw 'The .NET Framework 3.5 feature is not enabled on this PC (Windows Features > .NET Framework 3.5).' }
$dist = Join-Path $root 'dist'
New-Item -ItemType Directory -Force $dist | Out-Null
$opts = @('/nologo', '/noconfig', '/target:winexe', '/platform:x86', '/optimize+', '/warn:4', '/codepage:65001', "/out:$dist\XPerienceME.exe", "/win32manifest:$root\src\app.manifest",
    '/r:System.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll', '/r:System.Xml.dll', '/r:System.Management.dll', '/r:System.ServiceProcess.dll')
$opts += "/win32icon:$root\assets\XPerienceME.ico", "/resource:$root\assets\logon.ui,logon.ui"
& $csc $opts "$root\src\*.cs"
if ($LASTEXITCODE -ne 0) { throw "Compile failed ($LASTEXITCODE)" }
foreach ($f in 'README.md', 'LICENSE', 'install.cmd') { if (Test-Path "$root\$f") { Copy-Item "$root\$f" $dist -Force } }
"Built $dist\XPerienceME.exe"
