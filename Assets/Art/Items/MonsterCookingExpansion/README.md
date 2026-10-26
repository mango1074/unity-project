# Additional monster cooking sprites

Nine 64×64 transparent PNGs generated with PixelLab MCP / Pixflux on 2026-10-26.
Point filtering, Full Rect, 64 pixels per unit, mipmaps disabled, uncompressed.
Generation prompts and source exports: `outputs/monster-cooking-expansion-20261026/manifest.json`.

## Recipes

All six recipes require unlocking. The existing RecipeBookManager Inspector's **전체 레시피 해금 (이번 Play만)** button unlocks them for testing without persisting the unlock.

| Ingredient | Process | Dish | Base price |
|---|---|---|---|
| 맑은 젤리핵 | Pot / Boil | 슬라임 푸딩 | 280 |
| 맑은 젤리핵 | Stove | 젤리 구슬꼬치 | 320 |
| 돌껍질 집게살 | Pot / Boil | 집게살 찜 | 480 |
| 돌껍질 집게살 | Slice → Pot / Boil | 집게살 수프 | 520 |
| 번개알 | Frying Pan / Fry | 번개 오믈렛 | 500 |
| 번개알 | Pot / Boil | 황금 달걀찜 | 560 |

Pot is used for steaming and pudding because the game currently has no separate steamer or cooling station. The intermediate 손질한 집게살 intentionally shares the raw claw icon; no additional preparation artwork was generated.

## Food effects

All buffs last 60 seconds; effects are registered on PlayerFoodConsumer in 정은기 only.

| Dish | Heal | Temporary bonus |
|---|---|---|
| 슬라임 푸딩 | 30 | Max health +10 |
| 젤리 구슬꼬치 | 15 | Throw damage +2 |
| 집게살 찜 | 25 | Defence +5 |
| 집게살 수프 | 40 | Max health +25 |
| 번개 오믈렛 | 20 | Melee damage +3 |
| 황금 달걀찜 | 35 | Throw damage +3 |

## Acquisition and testing

Until dedicated monsters exist, new materials are independent additional drops, preserving every previous drop:

- Zombie1: 맑은 젤리핵, 35%.
- Zombie2: 돌껍질 집게살, 30%.
- Zombie3: 번개알, 25%.

Item IDs 3016–3025; items use the existing Ingredients / PreparedIngredients / Dishes folders.
Recipe and food effect assets are in their existing `Monsters` subfolders.
All ten items are in SaveItemCatalog. Existing grading, mastery, minigame adjustments and food consumption are reused.

For quick testing, select `Managers/InventoryManager` and add the three new ingredient assets to **Test Starting Items**, with **Use Test Starting Items** enabled. No automatic changes were made to the user's starting item list.
During Play, select `Managers/RecipeBookManager` to unlock the recipes, then press R to view the recipe book. F consumes held finished food.

Verified: six actual cooking paths and food effects, locked recipe guard, all three world drops and pickups, UI sprite display, and an in-memory save-data roundtrip retaining grade and negative price adjustment. No real save slots were written.
No runtime scripts, other scenes, town tiles or dungeon tiles were changed. The scene only gains six food effect references; Unity may also normalize internal tile sprite caches during saving.
