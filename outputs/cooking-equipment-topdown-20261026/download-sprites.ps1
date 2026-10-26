$ErrorActionPreference = 'Stop'
$taskManifest = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'manifest.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$taskDirectory = Join-Path $PSScriptRoot 'sprites'
New-Item -ItemType Directory -Path $taskDirectory -Force | Out-Null
foreach ($taskAsset in $taskManifest.assets) {
    $taskTarget = Join-Path $taskDirectory ($taskAsset.id + '.png')
    if (-not (Test-Path -LiteralPath $taskTarget)) { Invoke-WebRequest -Uri $taskAsset.download -OutFile $taskTarget -ErrorAction Stop }
}
