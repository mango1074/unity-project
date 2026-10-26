$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$taskDirectory = $PSScriptRoot
$taskManifest = Get-Content -LiteralPath (Join-Path $taskDirectory 'manifest.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$taskBitmap = New-Object System.Drawing.Bitmap(852, 968)
$taskGraphics = [System.Drawing.Graphics]::FromImage($taskBitmap)
$taskGraphics.Clear([System.Drawing.Color]::FromArgb(23, 28, 35))
$taskGraphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::NearestNeighbor
$taskGraphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::Half
$taskGraphics.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit
$taskFont = New-Object System.Drawing.Font('Malgun Gothic', 17, [System.Drawing.FontStyle]::Regular, [System.Drawing.GraphicsUnit]::Pixel)
$taskTitleFont = New-Object System.Drawing.Font('Malgun Gothic', 24, [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
$taskSmallFont = New-Object System.Drawing.Font('Malgun Gothic', 14, [System.Drawing.FontStyle]::Regular, [System.Drawing.GraphicsUnit]::Pixel)
$taskLight = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(242, 233, 213))
$taskGold = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(233, 185, 102))
$taskCard = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(42, 49, 59))
$taskCheckA = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(61, 67, 77))
$taskCheckB = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(66, 72, 82))
$taskCentered = New-Object System.Drawing.StringFormat
$taskCentered.Alignment = [System.Drawing.StringAlignment]::Center
$taskCentered.LineAlignment = [System.Drawing.StringAlignment]::Center
$taskGraphics.DrawString('MONSTER KITCHEN / 추가 재료와 요리', $taskTitleFont, $taskLight, 24, 22)
$taskHeaders = @('원재료', '완성 요리 A', '완성 요리 B')
for ($taskCol = 0; $taskCol -lt 3; $taskCol++) {
    $taskRect = New-Object System.Drawing.RectangleF((24 + $taskCol * 268), 72, 256, 30)
    $taskGraphics.DrawString($taskHeaders[$taskCol], $taskFont, $taskGold, $taskRect, $taskCentered)
}
$taskChecks = @()
for ($taskIndex = 0; $taskIndex -lt 9; $taskIndex++) {
    $taskAsset = $taskManifest.assets[$taskIndex]
    $taskCol = $taskIndex % 3
    $taskRow = [int][Math]::Floor($taskIndex / 3)
    $taskX = 24 + $taskCol * 268
    $taskY = 112 + $taskRow * 268
    $taskGraphics.FillRectangle($taskCard, $taskX, $taskY, 256, 252)
    for ($taskCy = 0; $taskCy -lt 24; $taskCy++) {
        for ($taskCx = 0; $taskCx -lt 24; $taskCx++) {
            $taskBrush = if (($taskCx + $taskCy) % 2 -eq 0) { $taskCheckA } else { $taskCheckB }
            $taskGraphics.FillRectangle($taskBrush, ($taskX + 32 + $taskCx * 8), ($taskY + 16 + $taskCy * 8), 8, 8)
        }
    }
    $taskSource = [System.Drawing.Bitmap]::FromFile((Join-Path $taskDirectory ('sprites/' + $taskAsset.id + '.png')))
    $taskTransparent = 0
    $taskEdge = 0
    $taskMinX = 64; $taskMinY = 64; $taskMaxX = -1; $taskMaxY = -1
    for ($taskPy = 0; $taskPy -lt $taskSource.Height; $taskPy++) {
        for ($taskPx = 0; $taskPx -lt $taskSource.Width; $taskPx++) {
            $taskAlpha = $taskSource.GetPixel($taskPx, $taskPy).A
            if ($taskAlpha -eq 0) { $taskTransparent++ }
            if ($taskAlpha -gt 0) {
                $taskMinX = [Math]::Min($taskMinX,$taskPx); $taskMinY = [Math]::Min($taskMinY,$taskPy)
                $taskMaxX = [Math]::Max($taskMaxX,$taskPx); $taskMaxY = [Math]::Max($taskMaxY,$taskPy)
                if ($taskPx -eq 0 -or $taskPy -eq 0 -or $taskPx -eq $taskSource.Width - 1 -or $taskPy -eq $taskSource.Height - 1) { $taskEdge++ }
            }
        }
    }
    $taskChecks += [PSCustomObject]@{id=$taskAsset.id;size="$($taskSource.Width)x$($taskSource.Height)";transparentPixels=$taskTransparent;edgePixels=$taskEdge;minPadding=(@($taskMinX,$taskMinY,(63-$taskMaxX),(63-$taskMaxY)) | Measure-Object -Minimum).Minimum}
    $taskTarget = New-Object System.Drawing.Rectangle(($taskX + 32), ($taskY + 16), 192, 192)
    $taskGraphics.DrawImage($taskSource, $taskTarget, 0, 0, 64, 64, [System.Drawing.GraphicsUnit]::Pixel)
    $taskSource.Dispose()
    $taskLabel = New-Object System.Drawing.RectangleF(($taskX + 4), ($taskY + 215), 248, 34)
    $taskGraphics.DrawString($taskAsset.ko, $taskFont, $taskLight, $taskLabel, $taskCentered)
}
$taskGraphics.DrawString('PixelLab MCP · 64×64 투명 PNG · 3배 확대 미리보기 · 게임 미적용', $taskSmallFont, $taskGold, 24, 934)
$taskBitmap.Save((Join-Path $taskDirectory 'monster-expansion-preview.png'), [System.Drawing.Imaging.ImageFormat]::Png)
$taskGraphics.Dispose(); $taskBitmap.Dispose()
foreach ($taskResource in @($taskFont,$taskTitleFont,$taskSmallFont,$taskLight,$taskGold,$taskCard,$taskCheckA,$taskCheckB,$taskCentered)) { $taskResource.Dispose() }
$taskChecks | Format-Table -AutoSize
