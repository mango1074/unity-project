Add-Type -AssemblyName System.Drawing
$taskSource = [System.Drawing.Bitmap]::FromFile((Join-Path (Get-Location) 'Assets/Gif/Super_Retro_Collection/Resources/Environments/original_atlas.png'))
Write-Output "Atlas: $($taskSource.Width)x$($taskSource.Height)"
$taskRegions = @(
    @{name='terrain';x=256;y=256;w=512;h=272},
    @{name='houses';x=1280;y=0;w=256;h=512},
    @{name='nature';x=256;y=0;w=512;h=256},
    @{name='props';x=1552;y=272;w=224;h=480}
)
foreach ($taskRegion in $taskRegions) {
    $taskBitmap = New-Object System.Drawing.Bitmap(($taskRegion.w * 2), ($taskRegion.h * 2))
    $taskGraphics = [System.Drawing.Graphics]::FromImage($taskBitmap)
    $taskGraphics.Clear([System.Drawing.Color]::FromArgb(60, 65, 70))
    $taskGraphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::NearestNeighbor
    $taskGraphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::Half
    $taskDest = New-Object System.Drawing.Rectangle(0, 0, ($taskRegion.w * 2), ($taskRegion.h * 2))
    $taskGraphics.DrawImage($taskSource, $taskDest, $taskRegion.x, $taskRegion.y, $taskRegion.w, $taskRegion.h, [System.Drawing.GraphicsUnit]::Pixel)
    $taskPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(60, 255, 255, 255))
    for ($taskX = 0; $taskX -lt $taskBitmap.Width; $taskX += 32) { $taskGraphics.DrawLine($taskPen, $taskX, 0, $taskX, $taskBitmap.Height) }
    for ($taskY = 0; $taskY -lt $taskBitmap.Height; $taskY += 32) { $taskGraphics.DrawLine($taskPen, 0, $taskY, $taskBitmap.Width, $taskY) }
    $taskBitmap.Save((Join-Path $PSScriptRoot ($taskRegion.name + '.png')), [System.Drawing.Imaging.ImageFormat]::Png)
    $taskPen.Dispose(); $taskGraphics.Dispose(); $taskBitmap.Dispose()
}
$taskSource.Dispose()
