# Builds redist\XPerienceME-browser_150r4.zip, the browser engine that Setup installs, from parts that are all open source:
#   Supermium 150 R4   its own files, without the closed progwrp files, Microsoft's files and its installer
#   open-progwrp       fills in for Windows functions that XP lacks
#   DWrite.dll         built here from Wine's DirectWrite (engine\wine) and FreeType, in place of Microsoft's
# Needs Zig 0.17.1 (winget install zig.zig). Downloads are checked against the hashes below. Nothing that is built here is run.
$ErrorActionPreference = 'Stop'; $e = $PSScriptRoot; $root = Split-Path $e; $out = "$root\redist\XPerienceME-browser_150r4.zip"
[Net.ServicePointManager]::SecurityProtocol = 'Tls12'; $ProgressPreference = 'SilentlyContinue'; Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
if (-not (Get-Command zig -ErrorAction SilentlyContinue)) { throw 'Zig is not installed. Run: winget install zig.zig' }
$tmp = Join-Path $env:TEMP ('xpme-engine-' + [guid]::NewGuid()); New-Item -ItemType Directory $tmp, "$tmp\o", "$tmp\ft", "$tmp\p", "$root\redist" -Force | Out-Null
function Get-Part($name, $url, $sha)
{
    $f = "$root\redist\$name"; if (-not (Test-Path $f)) { "Downloading $name" | Out-Host; Invoke-WebRequest $url -OutFile "$f.part" -UseBasicParsing; Move-Item "$f.part" $f }
    if ((Get-FileHash $f).Hash -ne $sha) { throw "$f is not the expected file. Delete it and try again." }; $f
}
try
{
    $sm = Get-Part 'supermium_150_32_nonsetup.zip' 'https://github.com/win32ss/supermium/releases/download/v150-r4/supermium_150_32_nonsetup.zip' '02D294BA574970BFF7808E53D440ED13CBD18E4F7D2ABF6CD2429505469458B5'
    $op = Get-Part 'open-progwrp-0.1.0.zip' 'https://github.com/windowsxpchan/open-progwrp/releases/download/v0.1.0/open-progwrp-0.1.0.zip' 'ED912D2E33D87705F40A05740AD826EE64A3B033BF645182BDBD575BE191FA87'
    $ft = Get-Part 'freetype-2.13.3.tar.gz' 'https://github.com/freetype/freetype/archive/refs/tags/VER-2-13-3.tar.gz' 'BC5C898E4756D373E0D991BAB053036C5EB2AA7C0D5C67E8662DDC6DA40C4103'
    & "$env:SystemRoot\System32\tar.exe" -xzf $ft -C "$tmp\ft" --strip-components=1; if ($LASTEXITCODE) { throw 'FreeType could not be unpacked.' }

    # ---- DWrite.dll ----
    $lib = [regex]::Match((zig env | Out-String), 'lib_dir\W+"([^"]+)"').Groups[1].Value -replace '\\\\', '\'
    $common = '-target x86-windows-gnu -mcpu=pentium4 -O2 -nostdlib -fno-stack-protector -fno-sanitize=undefined -fno-builtin-roundf -D_WIN32_WINNT=0x0A00 -D__MSVCRT_VERSION__=0x0700 -DHAVE_FREETYPE -DHAVE_FT2BUILD_H "-DSONAME_LIBFREETYPE=\"\"" -DFT2_BUILD_LIBRARY "-DFT_CONFIG_MODULES_H=<ftmodule.h>" -DFT_CONFIG_OPTION_NO_ASSEMBLER -w -Wno-incompatible-function-pointer-types ' +
        "-I `"$e\include`" -I `"$e\include\freetype-modules`" -I `"$e\wine\include`" -I `"$e\wine`" -I `"$tmp\ft\include`" -isystem `"$lib\libc\include\any-windows-any`""
    $src = @(Get-ChildItem "$e\wine\*.c", "$e\wine\shapers\*.c" | ForEach-Object { , @($_.FullName, '-include xp.h') }) + , @("$e\glue.c", '')
    foreach ($f in 'ftbase', 'ftinit', 'ftbbox', 'ftbitmap', 'ftglyph', 'ftsynth', 'ftmm', 'ftsystem', 'ftdebug') { $src += , @("$tmp\ft\src\base\$f.c", '') }
    foreach ($f in 'truetype', 'cff', 'type1', 'sfnt', 'psaux', 'psnames', 'pshinter', 'smooth', 'raster', 'autofit') { $src += , @("$tmp\ft\src\$f\$f.c", '') }; $src += , @("$tmp\ft\src\gzip\ftgzip.c", '')
    "Compiling $($src.Count) files"; $busy = @()
    foreach ($s in $src)
    {
        while (@($busy | Where-Object { -not $_.HasExited }).Count -ge [Math]::Max(2, [Environment]::ProcessorCount / 2)) { Start-Sleep -Milliseconds 50 }
        $name = [IO.Path]::GetFileNameWithoutExtension($s[0]); $i = New-Object Diagnostics.ProcessStartInfo 'zig', "cc $common $($s[1]) -c `"$($s[0])`" -o `"$tmp\o\$name.o`""; $i.UseShellExecute = $false; $i.CreateNoWindow = $true; $p = [Diagnostics.Process]::Start($i); $p | Add-Member File $name; $busy += $p
    }
    foreach ($p in $busy) { $p.WaitForExit(); if ($p.ExitCode) { throw "$($p.File).c did not compile" } }
    Push-Location "$tmp\o"; try
    {
        zig dlltool -m i386 -d "$e\msvcrt.def" -l crt.a; if ($LASTEXITCODE) { throw 'The import library was not made.' }
        zig cc -target x86-windows-gnu -nostdlib -shared -s -o DWrite.dll (Get-ChildItem *.o | ForEach-Object Name) "$e\dwrite.def" crt.a -lkernel32 -luser32 -lgdi32 -ladvapi32 '-Wl,-e,DllMain@12'; if ($LASTEXITCODE) { throw 'DWrite.dll did not link.' }
    }
    finally { Pop-Location }
    $b = [IO.File]::ReadAllBytes("$tmp\o\DWrite.dll"); $h = [BitConverter]::ToInt32($b, 60) + 24; foreach ($at in 40, 48) { $b[$h + $at] = 5; $b[$h + $at + 1] = 0; $b[$h + $at + 2] = 1; $b[$h + $at + 3] = 0 }; [IO.File]::WriteAllBytes("$tmp\p\DWrite.dll", $b) # runs on Windows 5.1, which is XP

    # ---- the package ----
    [IO.Compression.ZipFile]::ExtractToDirectory($op, "$tmp\op"); Get-ChildItem "$tmp\op" -Recurse -Filter *.dll | Copy-Item -Destination "$tmp\p"
    if (@(Get-ChildItem "$tmp\p\*.dll").Count -ne 12) { throw 'open-progwrp does not hold the 11 expected files.' }
    New-Item -ItemType Directory "$tmp\p\Licences" | Out-Null; Copy-Item "$e\licences\*" "$tmp\p\Licences"
    $leave = '^(p_\w+|pwp_\w+|pdxg|pwrp_k32|DWrite|dbghelp|d3dcompiler_47|ucrtbase|api-ms-win-.*)\.dll$|^(setup|uninstall)\.exe$|\.cmd$'
    if (Test-Path "$out.part") { Remove-Item "$out.part" }; $from = [IO.Compression.ZipFile]::OpenRead($sm); $to = [IO.Compression.ZipFile]::Open("$out.part", 'Create'); $left = @()
    try
    {
        foreach ($x in $from.Entries)
        {
            $n = $x.FullName -replace '\\', '/'; if (-not $x.Name -or -not $n.StartsWith('Supermium/')) { continue }; if ($x.Name -match $leave) { $left += $x.Name; continue }
            $a = $x.Open(); $c = $to.CreateEntry($n, 'Optimal'); $c.LastWriteTime = $x.LastWriteTime; $d = $c.Open(); try { $a.CopyTo($d) } finally { $d.Dispose(); $a.Dispose() }
        }
        foreach ($x in Get-ChildItem "$tmp\p" -Recurse -File) { [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($to, $x.FullName, 'Supermium/' + $x.FullName.Substring("$tmp\p\".Length).Replace('\', '/'), 'Optimal') }
    }
    finally { $to.Dispose(); $from.Dispose() }
    Move-Item "$out.part" $out -Force; "Left out: $($left -join ', ')"; "Built $out"
}
finally { if (Test-Path $tmp) { Remove-Item -Recurse -Force $tmp } }
