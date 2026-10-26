$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$taskArt = 'D:\dev\GitHub\unity-project\Assets\Art\UI\PixelLab\CookingEquipment'
$taskAssets = @('oven-open-v2','frying-pan-orthographic','cooking-pot-topdown-pixellab','stove-orthographic-red')
$taskBounds = @()
foreach ($taskId in $taskAssets) {
    $taskImage = [System.Drawing.Bitmap]::FromFile((Join-Path $taskArt ($taskId + '.png')))
    try {
        $taskMinX=128;$taskMinY=128;$taskMaxX=-1;$taskMaxY=-1
        for ($taskY=0;$taskY -lt $taskImage.Height;$taskY++) { for ($taskX=0;$taskX -lt $taskImage.Width;$taskX++) {
            if ($taskImage.GetPixel($taskX,$taskY).A -eq 0) { continue }
            $taskMinX=[Math]::Min($taskMinX,$taskX);$taskMinY=[Math]::Min($taskMinY,$taskY)
            $taskMaxX=[Math]::Max($taskMaxX,$taskX);$taskMaxY=[Math]::Max($taskMaxY,$taskY)
        }}
        $taskBounds += [PSCustomObject]@{id=$taskId;minX=$taskMinX;minY=$taskMinY;maxX=$taskMaxX+1;maxY=$taskMaxY+1}
    } finally { $taskImage.Dispose() }
}
$taskOriginal = [System.Drawing.Bitmap]::FromFile((Join-Path $taskArt 'stove-orthographic.png'))
$taskRed = [System.Drawing.Bitmap]::FromFile((Join-Path $taskArt 'stove-orthographic-red.png'))
$taskChanged=0;$taskUnexpected=0;$taskBlueRemaining=0
try {
    for ($taskY=0;$taskY -lt 128;$taskY++) { for ($taskX=0;$taskX -lt 128;$taskX++) {
        $taskBefore=$taskOriginal.GetPixel($taskX,$taskY);$taskAfter=$taskRed.GetPixel($taskX,$taskY)
        if ($taskAfter.A -gt 0 -and $taskAfter.R -eq 57 -and $taskAfter.G -eq 127 -and $taskAfter.B -eq 161) { $taskBlueRemaining++ }
        if ($taskBefore.ToArgb() -ne $taskAfter.ToArgb()) {
            $taskChanged++
            if (-not ($taskBefore.R -eq 57 -and $taskBefore.G -eq 127 -and $taskBefore.B -eq 161 -and $taskAfter.R -eq 217 -and $taskAfter.G -eq 54 -and $taskAfter.B -eq 32 -and $taskBefore.A -eq $taskAfter.A)) { $taskUnexpected++ }
        }
    }}
} finally { $taskOriginal.Dispose();$taskRed.Dispose() }
[PSCustomObject]@{bounds=$taskBounds;recoloredPixels=$taskChanged;unexpectedPixelChanges=$taskUnexpected;blueFlamePixelsRemaining=$taskBlueRemaining} | ConvertTo-Json -Depth 4 -Compress
