Add-Type -AssemblyName System.Drawing
$taskDirectory = $PSScriptRoot
$taskManifest = Get-Content -LiteralPath (Join-Path $taskDirectory 'manifest.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$taskBitmap = New-Object System.Drawing.Bitmap(1120, 1252)
$taskGraphics = [System.Drawing.Graphics]::FromImage($taskBitmap)
$taskGraphics.Clear([System.Drawing.Color]::FromArgb(23, 28, 35))
$taskGraphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::NearestNeighbor
$taskGraphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::Half
$taskGraphics.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit
$taskFont = New-Object System.Drawing.Font('Malgun Gothic', 15, [System.Drawing.FontStyle]::Regular, [System.Drawing.GraphicsUnit]::Pixel)
$taskTitleFont = New-Object System.Drawing.Font('Malgun Gothic', 25, [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
$taskSmallFont = New-Object System.Drawing.Font('Malgun Gothic', 14, [System.Drawing.FontStyle]::Regular, [System.Drawing.GraphicsUnit]::Pixel)
$taskLight = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(242, 233, 213))
$taskGold = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(233, 185, 102))
$taskCard = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(42, 49, 59))
$taskCheckA = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(61, 67, 77))
$taskCheckB = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(66, 72, 82))
$taskCentered = New-Object System.Drawing.StringFormat
$taskCentered.Alignment = [System.Drawing.StringAlignment]::Center
$taskCentered.LineAlignment = [System.Drawing.StringAlignment]::Center
$taskGraphics.DrawString('MONSTER KITCHEN / 몬스터 재료와 요리', $taskTitleFont, $taskLight, 28, 20)
$taskHeaders = @('원재료', '손질 재료', '완성 요리 A', '완성 요리 B')
for ($taskCol = 0; $taskCol -lt 4; $taskCol++) {
    $taskRect = New-Object System.Drawing.RectangleF((24 + $taskCol * 268), 72, 256, 30)
    $taskGraphics.DrawString($taskHeaders[$taskCol], $taskFont, $taskGold, $taskRect, $taskCentered)
}
$taskChecks = @()
for ($taskIndex = 0; $taskIndex -lt 16; $taskIndex++) {
    $taskAsset = $taskManifest.assets[$taskIndex]
    $taskCol = $taskIndex % 4
    $taskRow = [int][Math]::Floor($taskIndex / 4)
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
    $taskAlphaCount = 0
    $taskEdgeCount = 0
    for ($taskPy = 0; $taskPy -lt $taskSource.Height; $taskPy++) {
        for ($taskPx = 0; $taskPx -lt $taskSource.Width; $taskPx++) {
            $taskAlpha = $taskSource.GetPixel($taskPx, $taskPy).A
            if ($taskAlpha -eq 0) { $taskAlphaCount++ }
            if (($taskPx -eq 0 -or $taskPy -eq 0 -or $taskPx -eq $taskSource.Width - 1 -or $taskPy -eq $taskSource.Height - 1) -and $taskAlpha -gt 0) { $taskEdgeCount++ }
        }
    }
    $taskChecks += [PSCustomObject]@{ id = $taskAsset.id; size = "$($taskSource.Width)x$($taskSource.Height)"; transparentPixels = $taskAlphaCount; edgePixels = $taskEdgeCount }
    $taskTarget = New-Object System.Drawing.Rectangle(($taskX + 32), ($taskY + 16), 192, 192)
    $taskGraphics.DrawImage($taskSource, $taskTarget, 0, 0, 64, 64, [System.Drawing.GraphicsUnit]::Pixel)
    $taskSource.Dispose()
    $taskLabel = New-Object System.Drawing.RectangleF(($taskX + 4), ($taskY + 215), 248, 34)
    $taskGraphics.DrawString($taskAsset.ko, $taskFont, $taskLight, $taskLabel, $taskCentered)
}
$taskGraphics.DrawString('PixelLab MCP · 64×64 transparent PNG · 3× nearest-neighbor preview · 미적용 시안', $taskSmallFont, $taskGold, 28, 1212)
$taskBitmap.Save((Join-Path $taskDirectory 'monster-kitchen-preview.png'), [System.Drawing.Imaging.ImageFormat]::Png)
$taskGraphics.Dispose()
$taskBitmap.Dispose()
foreach ($taskResource in @($taskFont, $taskTitleFont, $taskSmallFont, $taskLight, $taskGold, $taskCard, $taskCheckA, $taskCheckB, $taskCentered)) { $taskResource.Dispose() }
$taskChecks | Format-Table -AutoSize
