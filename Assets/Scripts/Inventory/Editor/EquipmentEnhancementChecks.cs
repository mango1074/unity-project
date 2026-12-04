using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>실제 소지품/돈/저장 파일을 변경하지 않는 강화 회귀 검사.</summary>
public static class EquipmentEnhancementChecks
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static void Require(bool condition, string message)
    { if (!condition) throw new InvalidOperationException(message); }

    [MenuItem("Tools/Equipment/Run Enhancement Checks")]
    public static void RunMenu() => Debug.Log(Run());

    [MenuItem("Tools/Equipment/Run Runtime Enhancement Checks")]
    public static void RunRuntimeChecks()
    {
        if (!Application.isPlaying) throw new InvalidOperationException("Play mode only.");
        var live = UnityEngine.Object.FindAnyObjectByType<BlacksmithUI>();
        var inventory = UnityEngine.Object.FindAnyObjectByType<InventoryManager>();
        var money = MoneyManager.Instance;
        var recipes = (BlacksmithRecipe[])typeof(BlacksmithUI).GetField("recipes", Private).GetValue(live);
        var recipe = recipes.First(r => r.equipment.equipmentRarity == EquipmentRarity.Common && r.equipment.equipmentBonus.meleeDamage > 0);
        var originalItems = inventory.items;
        var equipment = EquipmentManager.Instance;
        var originalEquipment = Enumerable.Range(0, 4).Select(i => equipment.GetEquipped((EquipmentSlotType)i)).ToArray();
        int originalMoney = money.CurrentMoney;
        float originalTime = Time.timeScale;
        var root = new GameObject("Temporary enhancement UI checks");
        var smith = root.AddComponent<BlacksmithUI>();
        try
        {
            Time.timeScale = 0;
            Set(smith, "recipes", recipes); Set(smith, "inventory", inventory); Set(smith, "money", money);
            Set(smith, "maxCraftableRarity", EquipmentRarity.Rare);
            EquipmentEnhancement.TryGetCost(recipe.equipment, recipe, out int price, out var costs, out _);
            inventory.items = costs.Select(c => new InventorySlot { item = c.Key, count = c.Value * 20 }).ToList();
            inventory.items.Add(new InventorySlot { item = recipe.equipment, count = 2 });
            money.RestoreMoney(10000);
            Call(smith, "Build", new object[] { null });
            Call(smith, "SwitchMode", true);
            Select(smith, recipe.equipment);
            var button = ((GameObject)Get(smith, "canvasRoot")).GetComponentsInChildren<UnityEngine.UI.Button>()
                .Single(b => b.name == "Forge");
            Require(button.interactable, "Upgrade button should be ready");
            // 버튼이 호출하는 동일한 경로로 재료와 돈을 실제 차감합니다.
            button.onClick.Invoke();
            Require(money.CurrentMoney == 10000 - price, "Wrong charged money");
            var next = EquipmentEnhancement.Get(recipe.equipment, 1);
            Require(inventory.items.Single(s => s.item == next).count == 1 &&
                inventory.items.Single(s => s.item == recipe.equipment).count == 1, "Runtime one-item upgrade");
            foreach (var cost in costs) Require(inventory.items.Single(s => s.item == cost.Key).count == cost.Value * 19, "Wrong material consumption");
            var unchanged = inventory.items;
            money.RestoreMoney(0);
            Call(smith, "Refresh", new object[] { null });
            Require(!button.interactable, "Insufficient money button enabled");
            button.onClick.Invoke();
            Require(ReferenceEquals(unchanged, inventory.items) && money.CurrentMoney == 0, "Failed action changed inventory");
            money.RestoreMoney(10000);
            var wearing = (Item[])originalEquipment.Clone();
            wearing[(int)recipe.equipment.equipmentSlot] = recipe.equipment;
            equipment.RestoreEquipment(wearing);
            float attackBefore = Manager.Instance.Stats.Current.meleeDamage;
            Call(smith, "SwitchMode", true);
            Select(smith, recipe.equipment); // 목록 앞쪽의 착용 장비 선택
            button.onClick.Invoke();
            Require(equipment.GetEquipped(recipe.equipment.equipmentSlot) == next, "Equipped item not upgraded");
            Require(Mathf.Approximately(Manager.Instance.Stats.Current.meleeDamage,
                attackBefore + recipe.equipment.equipmentBonus.meleeDamage * EquipmentEnhancement.BonusPerLevel), "Equipped stats not refreshed");
            Require(inventory.items.Single(s => s.item == recipe.equipment).count == 1, "Equipped upgrade consumed spare equipment");
            equipment.RestoreEquipment(originalEquipment);
            Call(smith, "SwitchMode", false);
            Call(smith, "SwitchMode", true);
            Select(smith, next);
            Canvas.ForceUpdateCanvases();
            Call(smith, "Fit");
            var effects = (UnityEngine.UI.Text)Get(smith, "effects");
            Require(effects.text.Contains("+1 → +2") && effects.text.Contains("→"), "Enhancement comparison missing");
            Require(effects.rectTransform.rect.height >= effects.preferredHeight, "Effects text clipped");
            // 검증 후 표시만 남겨 화면 검토가 가능하게 합니다. 아래 finally에서 실제 소지품/돈은 복구합니다.
            foreach (var action in root.GetComponentsInChildren<UnityEngine.UI.Button>()) action.interactable = false;
            root.name = "Enhancement UI verification preview (stop Play to close)";
            Debug.Log("Runtime enhancement checks PASS: actual button, exact money/material costs, one-item upgrade, insufficient money no-op, equipped upgrade/stat refresh, mode switching, scroll layout. Preview uses temporary data; no save written.");
        }
        catch { UnityEngine.Object.Destroy(root); throw; }
        finally
        {
            inventory.items = originalItems;
            equipment.RestoreEquipment(originalEquipment);
            money.RestoreMoney(originalMoney);
            inventory.SendMessage("RefreshInventoryUI", SendMessageOptions.DontRequireReceiver);
            Time.timeScale = originalTime;
        }
    }

    private static object Get(object target, string name) => target.GetType().GetField(name, Private).GetValue(target);
    private static void Set(object target, string name, object value) => target.GetType().GetField(name, Private).SetValue(target, value);
    private static void Call(object target, string name, params object[] args) => target.GetType().GetMethod(name, Private).Invoke(target, args);
    private static void Select(BlacksmithUI smith, Item item)
    {
        var targets = (System.Collections.IList)Get(smith, "enhancementTargets");
        for (int i = 0; i < targets.Count; i++)
            if ((Item)targets[i].GetType().GetField("item").GetValue(targets[i]) == item)
            { Set(smith, "selected", i); Call(smith, "Refresh", new object[] { null }); return; }
        throw new InvalidOperationException("Preview item not found");
    }

    public static string Run()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Edit mode only.");
        var smith = UnityEngine.Object.FindAnyObjectByType<BlacksmithUI>();
        Require(smith != null, "Open a scene with BlacksmithUI first.");
        var recipes = (BlacksmithRecipe[])typeof(BlacksmithUI).GetField("recipes", Private).GetValue(smith);
        var catalog = AssetDatabase.LoadAssetAtPath<SaveAssetCatalog>(SaveAssetCatalog.EditorAssetPath);
        int checkedStages = 0;
        foreach (var recipe in recipes)
        {
            var basis = recipe.equipment;
            string original = EditorJsonUtility.ToJson(basis);
            string baseId = catalog.GetId(basis);
            Require(catalog.Resolve(baseId) == basis, "Old save compatibility");
            for (int level = 0; level < EquipmentEnhancement.MaxLevel; level++)
            {
                var item = EquipmentEnhancement.Get(basis, level);
                var next = EquipmentEnhancement.Get(item, level + 1);
                Require(EquipmentEnhancement.TryGetCost(item, recipe, out int price, out var costs, out _), "Missing upgrade costs");
                Require(price == (int)Math.Ceiling(recipe.price * (1 + (level + 1) * 3) / 10.0), "Money rounding");
                Require(catalog.Resolve(catalog.GetId(next)) == next, "Upgraded save round trip");
                var saved = new SavedItem { hasItem = true, id = catalog.GetId(next), count = 1 };
                Require(catalog.Resolve(JsonUtility.FromJson<SavedItem>(JsonUtility.ToJson(saved)).id) == next, "JSON item restoration");
                Require(next.equipmentRarity == basis.equipmentRarity && next.itemId == basis.itemId, "Tier/discovery identity changed");
                var owned = new InventorySlot { item = item, count = 2 };
                var source = costs.Select(c => new InventorySlot { item = c.Key, count = c.Value }).ToList();
                source.Add(owned);
                Require(Plan(source, source.Count + 1, item, owned, costs, out var result), "Valid enhancement rejected");
                Require(owned.count == 2 && source.Count == costs.Count + 1, "Planning mutated source");
                Require(result.Count == 2 && result.Single(s => s.item == item).count == 1 &&
                    result.Single(s => s.item == next).count == 1, "Must enhance exactly one item");
                source[0].count--;
                Require(!Plan(source, 30, item, owned, costs, out _), "Missing material accepted");
                source[0].count++;
                foreach (var slot in source) if (slot != owned) slot.count++;
                Require(!Plan(source, source.Count, item, owned, costs, out _), "Full inventory must reject split stack");
                owned.count = 1;
                Require(Plan(source, source.Count, item, owned, costs, out _), "Single item replacement should reuse space");
                Require(Plan(source, source.Count, item, null, costs, out var equippedResult) &&
                    equippedResult.Single(s => s.item == item).count == 1, "Equipped upgrade consumed a spare item");
                checkedStages++;
            }
            Require(!EquipmentEnhancement.TryGetCost(EquipmentEnhancement.Get(basis, 3), recipe, out _, out _, out _), "Max upgrade accepted");
            Require(catalog.Resolve(baseId + ":enhancement:4") == null && catalog.Resolve(baseId + ":enhancement:-1") == null,
                "Invalid saved level accepted");
            Require(original == EditorJsonUtility.ToJson(basis), "Original item asset mutated");
        }
        CheckStats(recipes.First(r => r.equipment.equipmentBonus.meleeDamage > 0).equipment);
        var attackItem = recipes.First(r => r.equipment.equipmentBonus.meleeDamage > 0).equipment;
        Require(EquipmentComparison.Describe(null, attackItem).Contains("26733B"), "Upgrade comparison color");
        Require(EquipmentComparison.Describe(attackItem, null).Contains("B43C32"), "Downgrade comparison color");
        Require(EquipmentComparison.Describe(attackItem, attackItem).Contains("동일"), "Equal comparison");
        return $"Equipment enhancement checks PASS: {checkedStages} stages; costs, missing materials, capacity, one-item split, legacy/JSON saves, invalid levels, unchanged assets, equipped stats, comparison.";
    }

    private static bool Plan(List<InventorySlot> source, int capacity, Item item, InventorySlot owned,
        Dictionary<Item, int> costs, out List<InventorySlot> result)
    {
        object[] args = { source, capacity, item, owned, costs, null, null };
        bool success = (bool)typeof(EquipmentEnhancement).GetMethod("TryPlan", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, args);
        result = (List<InventorySlot>)args[5];
        return success;
    }

    private static void CheckStats(Item item)
    {
        var preview = EditorSceneManager.NewPreviewScene();
        try
        {
            var go = new GameObject("Isolated enhancement stats check");
            SceneManager.MoveGameObjectToScene(go, preview);
            var stats = go.AddComponent<PlayerStats>();
            typeof(PlayerStats).GetMethod("Awake", Private).Invoke(stats, null);
            var equipment = go.AddComponent<EquipmentManager>();
            typeof(EquipmentManager).GetField("playerStats", Private).SetValue(equipment, stats);
            float baseline = stats.Current.meleeDamage;
            var items = new Item[4];
            items[(int)item.equipmentSlot] = EquipmentEnhancement.Get(item, 3);
            equipment.RestoreEquipment(items);
            Require(Mathf.Approximately(stats.Current.meleeDamage, baseline + item.equipmentBonus.meleeDamage * 1.3f), "Equipped upgrade stats");
            equipment.RestoreEquipment(null);
            Require(Mathf.Approximately(stats.Current.meleeDamage, baseline), "Unequip left bonus behind");
        }
        finally { EditorSceneManager.ClosePreviewScene(preview); }
    }
}
