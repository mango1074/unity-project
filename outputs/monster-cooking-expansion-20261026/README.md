# Monster Kitchen — additional sprite preview

PixelLab MCP / Pixflux, 2026-10-26. Nine selected sprites, each native 64×64 RGBA PNG.
Initially generated as a preview; subsequently integrated into the game at the user's request. Integration details: `Assets/Art/Items/MonsterCookingExpansion/README.md`. Reproducible editor-only setup and verification code are included beside this file.

| Ingredient | Dish A | Dish B |
|---|---|---|
| 맑은 젤리핵 | 슬라임 푸딩 | 젤리 구슬꼬치 |
| 돌껍질 집게살 | 집게살 찜 | 집게살 수프 |
| 번개알 | 번개 오믈렛 | 황금 달걀찜 |

`monster-expansion-preview.png` shows the selected images at 3× nearest-neighbor enlargement.
The checkerboard is a preview backdrop only; individual sprites have real transparency.
All selected images have zero opaque edge pixels and at least four pixels of transparent padding.

`manifest.json` contains the full generation prompts, selected file IDs, job IDs and export URLs.
The claw ingredient and steamed claw were regenerated to improve their silhouette; the selected files have a `-v2` suffix.
Their unselected first attempts remain in `sprites/` as drafts, but are excluded from the ZIP.

The ZIP contains only the nine selected PNGs, manifest, README, and contact sheet.
