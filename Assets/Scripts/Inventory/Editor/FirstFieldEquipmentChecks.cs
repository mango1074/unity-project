using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// 실제 세이브 대신 임시 Preview Scene에서 제작 계획/지급 목록을 검증합니다.
public static class FirstFieldEquipmentChecks
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    public static string Run()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Edit mode only.");
        var liveSmith = UnityEngine.Object.FindAnyObjectByType<BlacksmithUI>();
        var recipes = (BlacksmithRecipe[])typeof(BlacksmithUI).GetField("recipes", Private).GetValue(liveSmith);
        var settings = GameplayTestSettings.Current;
        bool previousTest = settings.enableTestGrants;
        var preview = EditorSceneManager.NewPreviewScene();
        var passed = new List<string>();
        try
        {
            var go = new GameObject("Isolated equipment checks");
            SceneManager.MoveGameObjectToScene(go, preview);
            var inventory = go.AddComponent<InventoryManager>();
            var money = go.AddComponent<MoneyManager>();
            money.RestoreMoney(100000);
            var smith = go.AddComponent<BlacksmithUI>();
            Set(smith, "inventory", inventory); Set(smith, "money", money);
            Set(smith, "maxCraftableRarity", EquipmentRarity.Rare);
            int craftable = 0;
            foreach (var recipe in recipes)
            {
                Check(recipe.TryGetMaterials(out var costs), "Invalid recipe " + recipe.equipment.name);
                inventory.items = costs.Select(c => new InventorySlot { item = c.Key, count = c.Value }).ToList();
                var before = inventory.items.Select(s => s.count).ToArray();
                bool expected = recipe.equipment.equipmentRarity <= EquipmentRarity.Rare;
                bool success = Plan(smith, recipe, out var result);
                Check(success == expected, "Tier gate " + recipe.equipment.name);
                Check(before.SequenceEqual(inventory.items.Select(s => s.count)), "Planning changed input inventory");
                if (!expected) continue;
                craftable++;
                Check(result.Count == 1 && result[0].item == recipe.equipment && result[0].count == 1, "Exact multi-material consumption");
                for (int i = 0; i < inventory.items.Count; i++)
                {
                    inventory.items[i].count--;
                    Check(!Plan(smith, recipe, out _), "Missing material accepted");
                    inventory.items[i].count++;
                }
            }
            Check(craftable == 48, "Expected 48 first-field recipes");
            passed.Add("48 recipes: exact costs, each missing ingredient, 24 higher-tier recipes blocked");

            var rare = recipes.First(r => r.equipment.equipmentRarity == EquipmentRarity.Rare);
            rare.TryGetMaterials(out var rareCosts);
            inventory.items = rareCosts.Select(c => new InventorySlot { item = c.Key, count = c.Value + 1 }).ToList();
            Set(inventory, "maxSlotCount", inventory.items.Count);
            Check(!Plan(smith, rare, out _), "Full bag accepted");
            Set(inventory, "maxSlotCount", 27);
            money.RestoreMoney(rare.price - 1);
            Check(!Plan(smith, rare, out _), "Insufficient money accepted");
            money.RestoreMoney(100000);
            var duplicate = new BlacksmithRecipe { equipment = rare.equipment, material = rare.material,
                materialCount = 2, price = 1, additionalMaterials = new[] { new BlacksmithMaterial { item = rare.material, count = 3 } } };
            inventory.items = new List<InventorySlot> { new InventorySlot { item = rare.material, count = 4 } };
            Check(!Plan(smith, duplicate, out _), "Duplicate ingredients not combined");
            inventory.items[0].count = 5;
            Check(Plan(smith, duplicate, out _), "Duplicate ingredients total rejected");
            var dish = AssetDatabase.FindAssets("t:Item").Select(g => AssetDatabase.LoadAssetAtPath<Item>(AssetDatabase.GUIDToAssetPath(g))).First(i => i != null && i.itemType == ItemType.Dish);
            inventory.items.Add(new InventorySlot { item = dish, count = 1, dishGrade = DishGrade.High });
            Check(Plan(smith, duplicate, out var withDish) && withDish.Any(s => s.item == dish && s.count == 1), "Dish consumed");
            passed.Add("Full inventory, insufficient money, duplicate costs, dishes preserved");

            var liveChests = SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<StorageChest>(true)).ToArray();
            foreach (bool test in new[] { false, true })
            {
                settings.enableTestGrants = test;
                Check(GameplayTestSettings.StartingMoney(0) == (test ? settings.testStartingMoney : settings.normalStartingMoney), "Starting money mode");
                int equipment = 0, bossMaterials = 0;
                foreach (var source in liveChests)
                {
                    var chestGo = new GameObject("Chest check"); SceneManager.MoveGameObjectToScene(chestGo, preview);
                    chestGo.AddComponent<BoxCollider2D>().isTrigger = true;
                    var chest = chestGo.AddComponent<StorageChest>();
                    EditorJsonUtility.FromJsonOverwrite(EditorJsonUtility.ToJson(source), chest);
                    chest.RestoreItems(null); chest.RestoreStarterEquipmentState(false);
                    int count = chest.Items.Sum(s => s.count);
                    if (!test) Check(count == 0, "Normal mode starter grant: " + source.name);
                    chest.RestoreStarterEquipmentState(true);
                    Check(chest.Items.Sum(s => s.count) == count, "Repeated starter grant");
                    equipment += chest.Items.Where(s => s.item.itemType == ItemType.Equipment).Sum(s => s.count);
                    bossMaterials += chest.Items.Where(s => s.item.name == "ThunderEgg").Sum(s => s.count);
                }
                Check(equipment == (test ? 14 : 0), "Starter equipment count");
                Check(bossMaterials == (test ? 10 : 0), "Starter boss material count");
            }
            passed.Add("Normal/test chests 0/14 gear, 0/10 boss materials, money 0/1000000, no double grant");

            int rareBossCost = recipes.Where(r => r.equipment.equipmentRarity == EquipmentRarity.Rare).Sum(r => r.materialCount);
            foreach (string boss in new[] { "Boss1", "Boss2" })
            {
                var data = AssetDatabase.LoadAssetAtPath<EnemyData>("Assets/Data/EnemyData/" + boss + ".asset");
                var drop = data.deathDrops.Single(d => d.item.name == "ThunderEgg");
                Check(drop.chancePercent == 100 && drop.quantity == (boss == "Boss1" ? 3 : 12), "Boss material budget");
            }
            Check(rareBossCost == 24, "Rare set total cost");
            passed.Add("12 rare pieces require 24 ThunderEgg; Boss1 guarantees 3, Boss2 guarantees 12");
            return string.Join("\n", passed);
        }
        finally
        {
            settings.enableTestGrants = previousTest;
            EditorSceneManager.ClosePreviewScene(preview);
        }
    }

    private static void Set(object target, string name, object value) => target.GetType().GetField(name, Private).SetValue(target, value);
    private static bool Plan(BlacksmithUI smith, BlacksmithRecipe recipe, out List<InventorySlot> result)
    {
        var args = new object[] { recipe, null, null };
        bool ok = (bool)typeof(BlacksmithUI).GetMethod("TryPlan", Private).Invoke(smith, args);
        result = args[1] as List<InventorySlot>;
        return ok;
    }
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
