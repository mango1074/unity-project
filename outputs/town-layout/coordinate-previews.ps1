Add-Type -AssemblyName System.Drawing
$taskSource = [System.Drawing.Bitmap]::FromFile((Join-Path (Get-Location) 'Assets/Gif/Super_Retro_Collection/Resources/Environments/original_atlas.png'))
$taskRegions = @(
    @{name='terrain-coords';x=272;y=352;w=320;h=160},
    @{name='house-coords';x=1296;y=16;w=224;h=240},
    @{name='nature-coords';x=272;y=16;w=160;h=224},
    @{name='stall-coords';x=1296;y=272;w=224;h=144},
    @{name='prop-coords';x=1552;y=272;w=224;h=240}
)
$taskFont = New-Object System.Drawing.Font('Consolas', 12, [System.Drawing.FontStyle]::Regular, [System.Drawing.GraphicsUnit]::Pixel)
foreach ($taskRegion in $taskRegions) {
    $taskBitmap = New-Object System.Drawing.Bitmap(($taskRegion.w * 3 + 48), ($taskRegion.h * 3 + 32))
    $taskGraphics = [System.Drawing.Graphics]::FromImage($taskBitmap)
    $taskGraphics.Clear([System.Drawing.Color]::FromArgb(46, 52, 60))
    $taskGraphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::NearestNeighbor
    $taskGraphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::Half
    $taskDest = New-Object System.Drawing.Rectangle(48, 32, ($taskRegion.w * 3), ($taskRegion.h * 3))
    $taskGraphics.DrawImage($taskSource, $taskDest, $taskRegion.x, $taskRegion.y, $taskRegion.w, $taskRegion.h, [System.Drawing.GraphicsUnit]::Pixel)
    $taskPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(55, 255, 255, 255))
    for ($taskX = 0; $taskX -lt $taskRegion.w; $taskX += 16) {
        $taskGraphics.DrawString(($taskRegion.x + $taskX).ToString(), $taskFont, [System.Drawing.Brushes]::White, ($taskX * 3 + 50), 8)
        $taskGraphics.DrawLine($taskPen, ($taskX * 3 + 48), 32, ($taskX * 3 + 48), $taskBitmap.Height)
    }
    for ($taskY = 0; $taskY -lt $taskRegion.h; $taskY += 16) {
        $taskGraphics.DrawString(($taskRegion.y + $taskY).ToString(), $taskFont, [System.Drawing.Brushes]::White, 6, ($taskY * 3 + 36))
        $taskGraphics.DrawLine($taskPen, 48, ($taskY * 3 + 32), $taskBitmap.Width, ($taskY * 3 + 32))
    }
    $taskBitmap.Save((Join-Path $PSScriptRoot ($taskRegion.name + '.png')), [System.Drawing.Imaging.ImageFormat]::Png)
    $taskPen.Dispose(); $taskGraphics.Dispose(); $taskBitmap.Dispose()
}
$taskFont.Dispose(); $taskSource.Dispose()
