$ErrorActionPreference = 'Stop'
$taskManifest = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'manifest.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$taskTarget = Join-Path $PSScriptRoot ($taskManifest.asset + '.png')
if (-not (Test-Path -LiteralPath $taskTarget)) { Invoke-WebRequest -Uri $taskManifest.download -OutFile $taskTarget -ErrorAction Stop }
$taskDestination = 'D:\dev\GitHub\unity-project\Assets\Art\UI\PixelLab\CookingEquipment\stove-orthographic-red.png'
if (-not (Test-Path -LiteralPath $taskDestination)) { Copy-Item -LiteralPath $taskTarget -Destination $taskDestination }
elseif ((Get-FileHash -LiteralPath $taskTarget).Hash -ne (Get-FileHash -LiteralPath $taskDestination).Hash) { throw 'Existing red stove sprite differs.' }
