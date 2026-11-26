using UnityEngine;

public enum EquipmentRarity { Common, Uncommon, Rare, Epic, Legendary }
public enum EquipmentDiscipline { General, Hunting, Gathering, Cooking }

public static class EquipmentRarityStyle
{
    public static string Name(EquipmentRarity rarity) => rarity switch
    {
        EquipmentRarity.Uncommon => "고급", EquipmentRarity.Rare => "희귀",
        EquipmentRarity.Epic => "영웅", EquipmentRarity.Legendary => "전설", _ => "일반"
    };

    public static string Discipline(EquipmentDiscipline discipline) => discipline switch
    {
        EquipmentDiscipline.Hunting => "사냥", EquipmentDiscipline.Gathering => "채집",
        EquipmentDiscipline.Cooking => "요리", _ => "공용"
    };

    // 밝은 종이와 어두운 패널 각각에서 읽히도록 같은 계열의 색을 사용합니다.
    public static Color NameColor(Item item, bool darkPanel = false)
    {
        if (item == null || item.itemType != ItemType.Equipment)
            return darkPanel ? TavernUiTheme.Cream : TavernUiTheme.Ink;
        return item.equipmentRarity switch
        {
            EquipmentRarity.Uncommon => darkPanel ? new Color32(111, 226, 137, 255) : new Color32(32, 104, 49, 255),
            EquipmentRarity.Rare => darkPanel ? new Color32(112, 183, 255, 255) : new Color32(33, 88, 168, 255),
            EquipmentRarity.Epic => darkPanel ? new Color32(218, 150, 255, 255) : new Color32(129, 49, 166, 255),
            EquipmentRarity.Legendary => darkPanel ? new Color32(255, 199, 81, 255) : new Color32(151, 75, 8, 255),
            _ => darkPanel ? new Color32(231, 231, 231, 255) : new Color32(73, 67, 62, 255)
        };
    }
}
