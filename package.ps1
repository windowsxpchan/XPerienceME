# Builds XPerienceME and packs dist\ into XPerienceME.iso, the easiest way to get files into a Windows XP VM.
# Put NetFx20SP2_x86.exe or dotnetfx35.exe in redist\ to include the .NET installer.
# Run engine\build.ps1 first to include the web browser's engine, or add -NoBrowser to leave it out.
# Keep an ISO that holds the .NET installer for yourself: it is Microsoft's.
param([switch]$NoDotNet, [switch]$NoBrowser)
$ErrorActionPreference = 'Stop'
& "$PSScriptRoot\build.ps1"
$stage = Join-Path $env:TEMP ("xpme-" + [guid]::NewGuid()); New-Item -ItemType Directory $stage | Out-Null
foreach ($f in 'XPerienceME.exe', 'install.cmd', 'README.md', 'LICENSE') { Copy-Item "$PSScriptRoot\dist\$f" $stage }
$net = 'NetFx20SP2_x86.exe', 'dotnetfx35.exe' | ForEach-Object { "$PSScriptRoot\redist\$_" } | Where-Object { Test-Path $_ } | Select-Object -First 1
if ($NoDotNet) { } elseif ($net) { Copy-Item $net $stage } else { Write-Warning '.NET installer not in redist\, so the ISO has no .NET' }
$web = Get-ChildItem "$PSScriptRoot\redist\XPerienceME-browser*.zip" -ErrorAction SilentlyContinue | Select-Object -Last 1
if ($NoBrowser) { } elseif ($web) { Copy-Item $web.FullName $stage } else { Write-Warning 'The browser engine is not in redist\, so the ISO has no browser. Run engine\build.ps1 to make it.' }
$cp = New-Object CodeDom.Compiler.CompilerParameters; $cp.CompilerOptions = '/unsafe'
Add-Type -CompilerParameters $cp -TypeDefinition @'
public static class IsoOut { public static unsafe void Save(string path, object stream, int size, int count) {
  var s = (System.Runtime.InteropServices.ComTypes.IStream)stream; var buf = new byte[size]; int n = 0;
  using (var f = System.IO.File.Create(path)) for (; count > 0; count--) { s.Read(buf, size, new System.IntPtr(&n)); f.Write(buf, 0, n); } } }
'@
$img = New-Object -ComObject IMAPI2FS.MsftFileSystemImage; $img.FileSystemsToCreate = 3; $img.VolumeName = 'XPERIENCEME'; $img.Root.AddTree($stage, $false)
$r = $img.CreateResultImage(); [IsoOut]::Save("$PSScriptRoot\dist\XPerienceME.iso", $r.ImageStream, $r.BlockSize, $r.TotalBlocks)
foreach ($o in $r.ImageStream, $r, $img) { [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($o) }; $o = $r = $img = $null; [GC]::Collect(); [GC]::WaitForPendingFinalizers()
Remove-Item -Recurse $stage; "Packed $PSScriptRoot\dist\XPerienceME.iso"
