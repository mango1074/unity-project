$ErrorActionPreference = 'Stop'
$taskRoot = 'D:\dev\GitHub\unity-project'
$taskManifest = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'manifest.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$taskDestination = Join-Path $taskRoot 'Assets/Art/Items/MonsterCookingExpansion'
New-Item -ItemType Directory -Path $taskDestination -Force | Out-Null
foreach ($taskAsset in $taskManifest.assets) {
    $taskSource = Join-Path $PSScriptRoot ('sprites/' + $taskAsset.id + '.png')
    $taskTarget = Join-Path $taskDestination ($taskAsset.id + '.png')
    if (Test-Path -LiteralPath $taskTarget) {
        if ((Get-FileHash -LiteralPath $taskSource).Hash -ne (Get-FileHash -LiteralPath $taskTarget).Hash) { throw "Existing sprite differs: $taskTarget" }
    } else { Copy-Item -LiteralPath $taskSource -Destination $taskTarget }
}
