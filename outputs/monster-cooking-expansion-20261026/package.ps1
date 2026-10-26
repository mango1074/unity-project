$ErrorActionPreference = 'Stop'
$taskDirectory = $PSScriptRoot
$taskManifest = Get-Content -LiteralPath (Join-Path $taskDirectory 'manifest.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$taskFiles = @($taskManifest.assets | ForEach-Object { Join-Path $taskDirectory ('sprites/' + $_.id + '.png') })
$taskFiles += @('manifest.json','README.md','monster-expansion-preview.png') | ForEach-Object { Join-Path $taskDirectory $_ }
Compress-Archive -LiteralPath $taskFiles -DestinationPath (Join-Path $taskDirectory 'monster-cooking-expansion-sprites.zip')
