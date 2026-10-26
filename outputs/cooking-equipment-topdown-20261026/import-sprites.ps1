$ErrorActionPreference = 'Stop'
$taskManifest = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'manifest.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$taskDestination = 'D:\dev\GitHub\unity-project\Assets\Art\UI\PixelLab\CookingEquipment'
foreach ($taskAsset in $taskManifest.assets) {
    $taskTarget = Join-Path $taskDestination ($taskAsset.id + '.png')
    $taskSource = Join-Path $PSScriptRoot ('sprites/' + $taskAsset.id + '.png')
    if (-not (Test-Path -LiteralPath $taskTarget)) { Copy-Item -LiteralPath $taskSource -Destination $taskTarget }
    elseif ((Get-FileHash -LiteralPath $taskTarget).Hash -ne (Get-FileHash -LiteralPath $taskSource).Hash) { throw "Existing sprite differs: $taskTarget" }
}
