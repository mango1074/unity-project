$ErrorActionPreference = 'Stop'
$taskDirectory = $PSScriptRoot
$taskManifest = Get-Content -LiteralPath (Join-Path $taskDirectory 'manifest.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$taskSpriteDirectory = Join-Path $taskDirectory 'sprites'
New-Item -ItemType Directory -Path $taskSpriteDirectory -Force | Out-Null
foreach ($taskAsset in $taskManifest.assets) {
    if (-not $taskAsset.download) { continue }
    $taskTarget = Join-Path $taskSpriteDirectory ($taskAsset.id + '.png')
    if (Test-Path -LiteralPath $taskTarget) { continue }
    Invoke-WebRequest -Uri $taskAsset.download -OutFile $taskTarget -ErrorAction Stop
    Write-Output $taskAsset.id
}
