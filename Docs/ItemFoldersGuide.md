# 아이템 폴더 안내

`Assets/Data/Items` 아래의 Item 에셋 89개를 Item Type 기준으로 정리했습니다.

| 폴더 | 용도 | 개수 | 예시 |
|---|---|---:|---|
| Ingredients | 기본 재료 | 21 | Apple, Meat, CoffeeBeans |
| PreparedIngredients | 손질·준비 재료 | 28 | SlicedMeat, Bread, BurgerKit |
| Dishes | 완성 요리 | 35 | Steak, Hamburger, Coffee |
| Equipment | 장비 | 4 | Helmet, Chestplate, Leggings, Boots |
| Consumables | 기타 소비 아이템 | 1 | Potion |

기존 Cooking과 Cooking/FoodPack의 아이템들은 위 폴더들로 옮겼습니다. 음식 에셋의 출처가 아니라 게임 안에서의 역할로 구분하므로, 같은 종류를 한곳에서 찾을 수 있습니다. 비어 있는 옛 폴더만 제거했으며 아이템은 삭제하지 않았습니다.

## 테스트할 때

1. Play를 끄고 `Managers > InventoryManager`를 선택합니다.
2. `Use Test Starting Items`를 켜고 `Test Starting Items`에 항목을 추가합니다.
3. 바로 먹어 보고 싶으면 **Dishes**, 직접 요리하려면 **Ingredients** 또는 **PreparedIngredients**에서 에셋을 드래그합니다.
4. 수량을 지정하고 씬을 저장한 뒤 Play를 실행합니다.

예: 햄버거를 바로 먹으려면 `Dishes/Hamburger`, 프라이팬으로 만들려면 `PreparedIngredients/BurgerKit`을 넣습니다. 손에 든 완성 요리는 F로 먹고 L로 효과를 확인합니다.

## 연결과 협업 주의점

Unity의 에셋 이동 기능을 사용해 `.meta`의 GUID(고유 식별자)를 유지했습니다. 폴더 위치만 변경했으며 Item ID·이름·능력치·가공 설정은 변경하지 않았습니다. 기존 레시피·음식 효과·씬 참조를 다시 드래그할 필요가 없습니다.

GitHub Desktop에서는 옛 경로 삭제와 새 경로 추가, 또는 이름 변경으로 보일 수 있습니다. **이동한 .asset과 .meta, 새 폴더의 .meta를 함께 커밋**해야 팀원에게도 연결이 유지됩니다. 이번 작업에서 커밋이나 push를 자동 실행하지는 않았습니다.

폴더는 정리 기준일 뿐 기능을 자동으로 바꾸지 않습니다. 새 아이템을 만들 때 Inspector의 Item Type도 올바르게 설정하세요. 빵(Bread)은 현재 요리 과정에서 쓰는 준비 재료이므로 PreparedIngredients에 있으며, 먹는 완성품인 토스트(Toast)는 Dishes에 있습니다.
