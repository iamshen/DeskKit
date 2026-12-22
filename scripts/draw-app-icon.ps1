# Rebuild with PowerShell 7 on Windows. Coordinates use a 256-unit artboard.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$dir = Join-Path $PSScriptRoot '../src/DeskKit.App/Assets'
function Draw-Card($x,$y,$width,$height,$radius,$top,$bottom) {
    $path = [Drawing.Drawing2D.GraphicsPath]::new()
    $d = 2*$radius
    foreach ($corner in @(($x,$y,180), (($x+$width-$d),$y,270), (($x+$width-$d),($y+$height-$d),0), ($x,($y+$height-$d),90))) {
        $path.AddArc($corner[0],$corner[1],$d,$d,$corner[2],90)
    }
    $path.CloseFigure()
    $brush = [Drawing.Drawing2D.LinearGradientBrush]::new(
        [Drawing.Rectangle]::new($x,($y-1),$width,($height+2)),
        [Drawing.ColorTranslator]::FromHtml($top),[Drawing.ColorTranslator]::FromHtml($bottom),90.0)
    $g.FillPath($brush,$path)
    $brush.Dispose()
    $path.Dispose()
}
$canvas = [Drawing.Bitmap]::new(1024,1024)
$g = [Drawing.Graphics]::FromImage($canvas)
$g.SmoothingMode = 'AntiAlias'
$g.ScaleTransform(4,4)
Draw-Card 8 8 240 240 55 '#329CFF' '#1543CF'
Draw-Card 30 54 196 145 28 '#1453C2' '#092F9F'
Draw-Card 47 38 112 112 17 '#79FBDE' '#24CEBD'
Draw-Card 143 38 66 112 17 '#FFE998' '#FFB546'
Draw-Card 47 64 162 80 16 '#FFFFFF' '#D7ECFF'
Draw-Card 47 90 162 58 15 '#B4DAFF' '#6FA9F8'
Draw-Card 30 119 196 103 28 '#103DB9' '#123BB3'
Draw-Card 30 109 196 103 28 '#FFFFFF' '#D5E9FF'
Draw-Card 85 142 86 20 10 '#1344B6' '#297CF3'
$g.Dispose()
$images = [ordered]@{}
foreach ($size in 16,20,24,32,40,48,64,96,128,256,44,50,150) {
    $b = [Drawing.Bitmap]::new($size,$size)
    $g = [Drawing.Graphics]::FromImage($b)
    $g.InterpolationMode = 'HighQualityBicubic'
    $g.PixelOffsetMode = 'Half'
    $g.DrawImage($canvas,0,0,$size,$size)
    $g.Dispose()
    $stream = [IO.MemoryStream]::new()
    $b.Save($stream,[Drawing.Imaging.ImageFormat]::Png)
    $name = switch ($size) { 44 {'Square44x44Logo'} 50 {'StoreLogo'} 150 {'Square150x150Logo'} }
    if ($name) { [IO.File]::WriteAllBytes("$dir/$name.png",$stream.ToArray()) }
    elseif ($size -gt 64) { $images.Add("$size",$stream.ToArray()) }
    else {
        # A bottom-up 32-bit DIB keeps PNG codecs out of the resident tray process.
        $stream.SetLength(0)
        $writer = [IO.BinaryWriter]::new($stream)
        $stride = [int][Math]::Ceiling($size/32.0) * 4
        $mask = [byte[]]::new($stride*$size)
        foreach ($field in @(40,$size,($size*2),0x200001,0,($size*$size*4),0,0,0,0)) {
            $writer.Write([int]$field)
        }
        for ($row=0; $row -lt $size; $row++) {
            for ($x=0; $x -lt $size; $x++) {
                $pixel = $b.GetPixel($x,$size-1-$row)
                $writer.Write($pixel.ToArgb())
                if (!$pixel.A) {
                    $index = $row*$stride + ($x -shr 3)
                    $mask[$index] = $mask[$index] -bor (128 -shr ($x % 8))
                }
            }
        }
        $writer.Write($mask)
        $images.Add("$size",$stream.ToArray())
        $writer.Dispose()
    }
    $stream.Dispose()
    $b.Dispose()
}
$canvas.Dispose()
$out = [IO.BinaryWriter]::new([IO.File]::Create("$dir/DeskKit.ico"))
try {
    $out.Write([uint32]65536)
    $out.Write([uint16]$images.Count)
    $offset = 6 + 16*$images.Count
    foreach ($key in $images.Keys) {
        $out.Write([uint32](([int]$key % 256)*257))
        $out.Write([uint16]1)
        $out.Write([uint16]32)
        $out.Write([uint32]$images[$key].Length)
        $out.Write([uint32]$offset)
        $offset += $images[$key].Length
    }
    foreach ($bytes in $images.Values) { $out.Write([byte[]]$bytes) }
} finally { $out.Dispose() }
