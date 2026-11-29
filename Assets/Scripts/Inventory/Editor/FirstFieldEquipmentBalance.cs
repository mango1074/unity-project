using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// 첫 필드의 지급품/제작법/드롭을 명시적으로 적용하는 편집기 도구입니다.
public static class FirstFieldEquipmentBalance
{
    private static readonly string[] Early = { "BeastFang", "Nightcap", "SlimeCore" };
    private static readonly string[] Later = { "ShieldCarapace", "BeastHide", "BlastScale" };

    [MenuItem("Tools/Equipment/Apply First Field Balance")]
    public static void Apply()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Stop Play mode first.");
        var scene = SceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/김민규.unity") throw new InvalidOperationException("Open 김민규 scene first.");
        var all = AssetDatabase.FindAssets("t:Item")
            .Select(g => AssetDatabase.LoadAssetAtPath<Item>(AssetDatabase.GUIDToAssetPath(g))).Where(i => i != null).ToArray();
        var smith = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BlacksmithUI>(true)).Single();
        ApplyRecipes(smith, all);
        ConfigureStartingRewards(scene, all);

        SetDrop("Zombie1", Find(all, "BeastFang"), 70, 1);
        SetDrop("Zombie1", Find(all, "Nightcap"), 70, 1);
        SetDrop("Zombie1", Find(all, "SlimeCore"), 60, 1);
        SetDrop("Zombie2", Find(all, "ShieldCarapace"), 80, 2);
        SetDrop("Zombie2", Find(all, "BeastHide"), 0, 1);
        SetDrop("Zombie3", Find(all, "BlastScale"), 100, 2);
        SetDrop("Zombie4", Find(all, "BeastHide"), 100, 2);
        // 중간 보스 3개, 최종 보스 12개. 희귀 12종에 필요한 총량은 24개.
        SetDrop("Boss1", Find(all, "ThunderEgg"), 100, 3);
        SetDrop("Boss2", Find(all, "ThunderEgg"), 100, 12);

        var dialogue = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>("Assets/Data/Dialogue/BlacksmithConversation.asset");
        var conversation = new SerializedObject(dialogue);
        conversation.FindProperty("nodes").GetArrayElementAtIndex(1).FindPropertyRelative("text").stringValue =
            "이곳에서는 일반, 고급, 희귀 장비를 만들 수 있소. 고급은 여러 몬스터의 재료가, 희귀는 보스에게 얻는 번개알과 몬스터 재료가 필요하오. 요리는 필요 없으니 재료와 제작비만 준비하시오.";
        conversation.ApplyModifiedProperties();
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("첫 필드 밸런스 적용: 희귀까지 제작, Boss1 번개알 3개 / Boss2 12개, 테스트 지급 OFF.");
    }

    [MenuItem("Tools/Equipment/Apply Test-Only Starting Rewards")]
    public static void ApplyStartingRewards()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Stop Play mode first.");
        var scene = SceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/김민규.unity") throw new InvalidOperationException("Open 김민규 scene first.");
        var all = AssetDatabase.FindAssets("t:Item")
            .Select(g => AssetDatabase.LoadAssetAtPath<Item>(AssetDatabase.GUIDToAssetPath(g))).Where(i => i != null).ToArray();
        ConfigureStartingRewards(scene, all);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    private static void ConfigureStartingRewards(Scene scene, Item[] all)
    {
        var settings = UnityEngine.Object.FindFirstObjectByType<GameplayTestSettings>();
        if (settings == null) settings = new GameObject("Gameplay Test Settings").AddComponent<GameplayTestSettings>();
        settings.enableTestGrants = false;
        settings.normalStartingMoney = 1000;
        settings.testStartingMoney = 1000000;
        EditorUtility.SetDirty(settings);
        foreach (var chest in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<StorageChest>(true)))
        {
            var so = new SerializedObject(chest);
            so.FindProperty("separateTestContents").boolValue = true;
            // 두루마리/반죽을 포함한 시작 선물은 모두 테스트 모드에서만 제공합니다.
            so.FindProperty("normalStarterEquipment").arraySize = 0;
            so.FindProperty("normalStarterItems").arraySize = 0;
            if (chest.name == "Home Storage Chest 1")
            {
                var gear = so.FindProperty("starterEquipment");
                foreach (string name in new[] { "Hunting_Common_Head", "Hunting_Common_Chest" })
                {
                    var item = Find(all, name);
                    bool exists = false;
                    for (int i = 0; i < gear.arraySize; i++)
                        exists |= gear.GetArrayElementAtIndex(i).objectReferenceValue == item;
                    if (!exists) { int index = gear.arraySize++; gear.GetArrayElementAtIndex(index).objectReferenceValue = item; }
                }
            }
            so.ApplyModifiedProperties();
        }
    }

    public static void ApplyRecipes(BlacksmithUI smith, Item[] all)
    {
        var so = new SerializedObject(smith);
        so.FindProperty("maxCraftableRarity").intValue = (int)EquipmentRarity.Rare;
        var recipes = so.FindProperty("recipes");
        for (int i = 0; i < recipes.arraySize; i++)
        {
            var entry = recipes.GetArrayElementAtIndex(i);
            var gear = entry.FindPropertyRelative("equipment").objectReferenceValue as Item;
            if (gear == null) continue;
            int profession = (int)gear.equipmentDiscipline - 1;
            if (profession < 0 || profession > 2) continue;
            int tier = (int)gear.equipmentRarity;
            if (tier > (int)EquipmentRarity.Rare) continue; // 후속 필드용 데이터는 보존.
            int slot = gear.equipmentSlot == EquipmentSlotType.Head ? 0 : gear.equipmentSlot == EquipmentSlotType.Chest ? 1 : gear.equipmentSlot == EquipmentSlotType.Feet ? 2 : 3;
            var extras = entry.FindPropertyRelative("additionalMaterials"); extras.arraySize = tier;
            entry.FindPropertyRelative("material").objectReferenceValue = Find(all, tier == 0 ? Early[profession] : tier == 1 ? Later[profession] : "ThunderEgg");
            entry.FindPropertyRelative("materialCount").intValue = tier == 2 ? 2 : (tier == 0 ? 2 : 3) + (slot == 1 ? 1 : 0);
            entry.FindPropertyRelative("price").intValue = tier == 0 ? 80 + slot * 20 : tier == 1 ? 180 + slot * 30 : 350 + slot * 50;
            if (tier >= 1) SetMaterial(extras.GetArrayElementAtIndex(0), Find(all, Early[profession]), tier == 1 ? 2 : 3);
            if (tier == 2) SetMaterial(extras.GetArrayElementAtIndex(1), Find(all, Later[profession]), 4);
            // 구 장비 12종도 같은 등급의 확장 장비와 맞춰 상위 등급보다 강해지는 역전을 방지.
            if (gear.itemId >= 2100 && gear.itemId <= 2111)
            {
                var template = Find(all, $"{gear.equipmentDiscipline}_{gear.equipmentRarity}_{gear.equipmentSlot}");
                gear.defenceBonus = template.defenceBonus;
                gear.equipmentBonus = template.equipmentBonus;
                gear.equipmentUtility = template.equipmentUtility;
                EditorUtility.SetDirty(gear);
            }
            // 판매 후 재구매로 소지금이 늘지 않게 유지.
            gear.price = entry.FindPropertyRelative("price").intValue / 4;
            EditorUtility.SetDirty(gear);
        }
        so.ApplyModifiedProperties();
    }

    private static Item Find(Item[] all, string name) => all.Single(i => i.name == name);
    private static void SetMaterial(SerializedProperty entry, Item item, int count)
    {
        entry.FindPropertyRelative("item").objectReferenceValue = item;
        entry.FindPropertyRelative("count").intValue = count;
    }
    private static void SetDrop(string enemy, Item item, float chance, int quantity)
    {
        var data = AssetDatabase.LoadAssetAtPath<EnemyData>("Assets/Data/EnemyData/" + enemy + ".asset");
        if (data == null) throw new InvalidOperationException("Missing " + enemy);
        var drop = data.deathDrops.Single(d => d.item == item);
        drop.chancePercent = chance; drop.quantity = quantity;
        EditorUtility.SetDirty(data);
    }
}
