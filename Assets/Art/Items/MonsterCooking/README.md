# Monster cooking sprites

16 transparent 64x64 PNG sprites generated with PixelLab MCP (Pixflux), 2026-10-26.
Imported with Point filtering, no mipmaps, uncompressed, Full Rect, 64 pixels per unit.
Original generation prompts and job IDs: `outputs/monster-cooking-20261026/manifest.json` in the project root.

## Items and recipes

Items use IDs 3000–3015 and are separated into `Assets/Data/Items/Ingredients/Monsters`, `PreparedIngredients/Monsters`, and `Dishes/Monsters`.
The eight recipes are in `Assets/Data/Recipes/Monsters` and appended to the existing RecipeDatabase.
All dish recipes require unlocking; the existing RecipeBookManager **Test/Unlock All Recipes (Play Mode)** command also unlocks these for the current test session.
Slicing itself is not locked because a prepared ingredient is shared by different recipes.

| Raw material | Preparation | Dish | Final station | Base price |
|---|---|---|---|---|
| 밤빛 버섯 | None | 밤빛 버섯구이 | Stove | 260 |
| 밤빛 버섯 | Slice | 밤빛 버섯수프 | Boil | 310 |
| 단단한 마수살 | Slice | 마수 스튜 | Boil | 400 |
| 단단한 마수살 | None | 바삭 마수구이 | Oven | 420 |
| 붉은 힘줄살 | Slice | 힘줄 볶음 | Fry | 450 |
| 붉은 힘줄살 | Slice | 붉은 고기꼬치 | Stove | 480 |
| 심홍 등심 | Slice | 심홍 스테이크 | Stove | 680 |
| 심홍 등심 | None | 심홍 통구이 | Oven | 760 |

Existing dish grading, recipe mastery, minigame price adjustments, and save/load catalog are reused.
New FoodBuffData assets are appended to the player in 정은기 only. No inventory scripts or other scene files are changed.

## Monster drops

Existing drops are retained; one independent material drop is added to each EnemyData:

- Zombie1: 밤빛 버섯, 50%.
- Zombie2: 단단한 마수살, 70%.
- Zombie3: 붉은 힘줄살, 80%.
- Boss1: 심홍 등심, 100%.

EnemyData assets are shared data: enemies referencing those assets use the new drop definitions in any scene.
PNG, item, recipe, food-effect, and folder `.meta` files must be committed together to preserve Unity references.
