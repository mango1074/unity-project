Add-Type -AssemblyName System.Drawing
$taskImage = [System.Drawing.Bitmap]::FromFile((Join-Path (Get-Location) 'Assets/Gif/Super_Retro_Collection/Resources/Environments/original_atlas.png'))
$taskBounds = @{x=272;y=16;w=496;h=240}
$taskSeen = New-Object 'bool[]' ($taskBounds.w * $taskBounds.h)
$taskComponents = @()
for ($taskY = 0; $taskY -lt $taskBounds.h; $taskY++) {
    for ($taskX = 0; $taskX -lt $taskBounds.w; $taskX++) {
        $taskIndex = $taskY * $taskBounds.w + $taskX
        if ($taskSeen[$taskIndex]) { continue }
        $taskSeen[$taskIndex] = $true
        if ($taskImage.GetPixel(($taskBounds.x + $taskX), ($taskBounds.y + $taskY)).A -lt 10) { continue }
        $taskQueue = New-Object 'System.Collections.Generic.Queue[int]'
        $taskQueue.Enqueue($taskIndex)
        $taskMinX = $taskMaxX = $taskX; $taskMinY = $taskMaxY = $taskY; $taskCount = 0
        while ($taskQueue.Count -gt 0) {
            $taskPoint = $taskQueue.Dequeue(); $taskPy = [int][Math]::Floor($taskPoint / $taskBounds.w); $taskPx = $taskPoint % $taskBounds.w
            $taskCount++; $taskMinX = [Math]::Min($taskMinX, $taskPx); $taskMaxX = [Math]::Max($taskMaxX, $taskPx); $taskMinY = [Math]::Min($taskMinY, $taskPy); $taskMaxY = [Math]::Max($taskMaxY, $taskPy)
            foreach ($taskDy in -1..1) { foreach ($taskDx in -1..1) {
                $taskNx = $taskPx + $taskDx; $taskNy = $taskPy + $taskDy
                if ($taskNx -lt 0 -or $taskNx -ge $taskBounds.w -or $taskNy -lt 0 -or $taskNy -ge $taskBounds.h) { continue }
                $taskNi = $taskNy * $taskBounds.w + $taskNx
                if ($taskSeen[$taskNi]) { continue }
                $taskSeen[$taskNi] = $true
                if ($taskImage.GetPixel(($taskBounds.x + $taskNx), ($taskBounds.y + $taskNy)).A -ge 10) { $taskQueue.Enqueue($taskNi) }
            } }
        }
        if ($taskCount -ge 180) { $taskComponents += [PSCustomObject]@{ pixels=$taskCount; x=($taskMinX + $taskBounds.x); y=($taskMinY + $taskBounds.y); w=($taskMaxX - $taskMinX + 1); h=($taskMaxY - $taskMinY + 1) } }
    }
}
$taskComponents | Sort-Object y,x | Select-Object -First 24 | Format-Table -AutoSize
$taskImage.Dispose()
