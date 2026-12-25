# Turns a 512 px logo render into logo-128.png and an XP-compatible icon (XP can't read PNG-compressed icon entries).
param([Parameter(Mandatory=$true)][string]$Png, [string]$Out)
if (-not $Out) { $Out = $PSScriptRoot }
Add-Type -AssemblyName System.Drawing
function Resize($src, $n) { $b = New-Object Drawing.Bitmap $n, $n; $g = [Drawing.Graphics]::FromImage($b); $g.InterpolationMode = 'HighQualityBicubic'; $g.PixelOffsetMode = 'HighQuality'; $g.DrawImage($src, 0, 0, $n, $n); $g.Dispose(); $b }
$src = [Drawing.Image]::FromFile($Png)
(Resize $src 128).Save("$Out\logo-128.png")
$sizes = 16, 24, 32, 48; $data = @()
foreach ($n in $sizes) {
    $b = Resize $src $n; $m = New-Object IO.MemoryStream; $w = New-Object IO.BinaryWriter $m; $mask = [int]([math]::Ceiling($n / 32) * 4 * $n)
    foreach ($v in 40, $n, ($n * 2)) { $w.Write([int]$v) }; $w.Write([int16]1); $w.Write([int16]32); foreach ($v in 0, ($n * $n * 4 + $mask), 0, 0, 0, 0) { $w.Write([int]$v) }
    for ($y = $n - 1; $y -ge 0; $y--) { for ($x = 0; $x -lt $n; $x++) { $w.Write([int]$b.GetPixel($x, $y).ToArgb()) } }
    $w.Write((New-Object byte[] $mask)); $data += , $m.ToArray()
}
$f = New-Object IO.MemoryStream; $w = New-Object IO.BinaryWriter $f; $w.Write([int16]0); $w.Write([int16]1); $w.Write([int16]$sizes.Count); $off = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) { $w.Write([byte]$sizes[$i]); $w.Write([byte]$sizes[$i]); $w.Write([int16]0); $w.Write([int16]1); $w.Write([int16]32); $w.Write([int]$data[$i].Length); $w.Write([int]$off); $off += $data[$i].Length }
$data | ForEach-Object { $w.Write([byte[]]$_) }; [IO.File]::WriteAllBytes("$Out\XPerienceME.ico", $f.ToArray())
