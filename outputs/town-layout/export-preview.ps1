Add-Type -AssemblyName System.Drawing
$townCapture = [System.Drawing.Image]::FromFile('D:\dev\GitHub\unity-project\Temp\TownQA\town-final-overview.png')
$townPreview = New-Object System.Drawing.Bitmap 702,557
$townGraphics = [System.Drawing.Graphics]::FromImage($townPreview)
try {
    $townGraphics.DrawImage($townCapture, [System.Drawing.Rectangle]::new(0,0,702,557), [System.Drawing.Rectangle]::new(503,58,702,557), [System.Drawing.GraphicsUnit]::Pixel)
    $townPreview.Save('D:\dev\GitHub\unity-project\outputs\town-layout\town-preview.png', [System.Drawing.Imaging.ImageFormat]::Png)
} finally {
    $townGraphics.Dispose()
    $townPreview.Dispose()
    $townCapture.Dispose()
}
