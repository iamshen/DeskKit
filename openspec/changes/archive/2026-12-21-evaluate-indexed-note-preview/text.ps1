param([string] $Output)
Add-Type -AssemblyName System.Drawing
$bitmap = [Drawing.Bitmap]::new(1920,1080)
$canvas = [Drawing.Graphics]::FromImage($bitmap)
$font = [Drawing.Font]::new('Microsoft YaHei UI',18)
try {
    $canvas.Clear([Drawing.Color]::White)
    $canvas.TextRenderingHint = [Drawing.Text.TextRenderingHint]::AntiAliasGridFit
    for ($line=0; $line -lt 20; $line++) {
        $canvas.DrawString("DeskKit 2026  文件与便签  $line  进度 65%   修改日期   12/21", $font,
            [Drawing.Brushes]::Black, 30, (20+46*$line))
    }
    $bitmap.Save((Join-Path $Output 'text.png'),[Drawing.Imaging.ImageFormat]::Png)
    for ($line=0; $line -lt 20; $line++) {
        $canvas.FillRectangle([Drawing.Brushes]::Gainsboro,900,(24+46*$line),600,20)
        $canvas.FillRectangle([Drawing.Brushes]::SteelBlue,900,(24+46*$line),(20+28*$line),20)
        $canvas.DrawString("同步完成 $line", $font, [Drawing.Brushes]::ForestGreen, 1510,(20+46*$line))
    }
    $bitmap.Save((Join-Path $Output 'dashboard.png'),[Drawing.Imaging.ImageFormat]::Png)
} finally {
    $font.Dispose()
    $canvas.Dispose()
    $bitmap.Dispose()
}
