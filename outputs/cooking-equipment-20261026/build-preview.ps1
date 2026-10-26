$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$taskRoot = 'D:\dev\GitHub\unity-project'
$taskCanvas = New-Object System.Drawing.Bitmap(1336,440)
$taskGraphics = [System.Drawing.Graphics]::FromImage($taskCanvas)
$taskGraphics.Clear([System.Drawing.Color]::FromArgb(23,28,35))
$taskGraphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::NearestNeighbor
$taskGraphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::Half
$taskFont = New-Object System.Drawing.Font('Malgun Gothic',20,[System.Drawing.FontStyle]::Bold,[System.Drawing.GraphicsUnit]::Pixel)
$taskBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(242,233,213))
$taskFiles = @('oven-applied.png','frying-pan-applied.png','pot-applied.png')
$taskLabels = @('오븐','프라이팬','냄비')
for($taskIndex=0;$taskIndex -lt 3;$taskIndex++) {
    $taskX = 16 + $taskIndex * 440
    $taskGraphics.DrawString($taskLabels[$taskIndex],$taskFont,$taskBrush,$taskX,12)
    $taskSource = [System.Drawing.Image]::FromFile((Join-Path $taskRoot ('Temp/CookingEquipmentQA/' + $taskFiles[$taskIndex])))
    try { $taskGraphics.DrawImage($taskSource,[System.Drawing.Rectangle]::new($taskX,48,424,368),[System.Drawing.Rectangle]::new(514,28,680,590),[System.Drawing.GraphicsUnit]::Pixel) }
    finally { $taskSource.Dispose() }
}
$taskCanvas.Save((Join-Path $PSScriptRoot 'cooking-equipment-applied.png'),[System.Drawing.Imaging.ImageFormat]::Png)
$taskGraphics.Dispose();$taskCanvas.Dispose();$taskFont.Dispose();$taskBrush.Dispose()
$taskManifest = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'manifest.json') -Raw -Encoding UTF8 | ConvertFrom-Json
foreach($taskAsset in $taskManifest.assets) {
    $taskSprite = [System.Drawing.Bitmap]::FromFile((Join-Path $PSScriptRoot ('sprites/' + $taskAsset.id + '.png')))
    try {
        $taskTransparent=0; $taskEdges=0
        for($taskY=0;$taskY -lt $taskSprite.Height;$taskY++) { for($taskX=0;$taskX -lt $taskSprite.Width;$taskX++) {
            $taskAlpha=$taskSprite.GetPixel($taskX,$taskY).A
            if($taskAlpha -eq 0) { $taskTransparent++ }
            elseif($taskX -eq 0 -or $taskY -eq 0 -or $taskX -eq $taskSprite.Width-1 -or $taskY -eq $taskSprite.Height-1) { $taskEdges++ }
        }}
        [PSCustomObject]@{id=$taskAsset.id;size="$($taskSprite.Width)x$($taskSprite.Height)";transparentPixels=$taskTransparent;opaqueEdgePixels=$taskEdges}
    } finally { $taskSprite.Dispose() }
}
