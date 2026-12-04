using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// 소지품/돈/해금/칼집을 복구하고 디스크에 저장하지 않는 실행 중 검사입니다.
public static class KnifePouchChecks
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    [MenuItem("Tools/Equipment/Check Knife Pouch (Play Mode)")]
    public static void Run()
    {
        if (!Application.isPlaying) throw new InvalidOperationException("Play mode only.");
        var manager = Manager.Instance;
        var stats = manager.Stats;
        var save = GameSaveManager.Instance;
        var inventory = UnityEngine.Object.FindAnyObjectByType<InventoryManager>();
        var money = MoneyManager.Instance;
        var liveSmith = UnityEngine.Object.FindAnyObjectByType<BlacksmithUI>();
        var catalog = KnifePouchUpgradeCatalog.Load();
        Check(catalog != null && catalog.Get(1) != null && catalog.Get(2) != null, "Catalog missing");
        Check(catalog.Get(2).requiredLocation != null, "Second upgrade must require exploration");
        var originalItems = inventory.items;
        int originalMoney = money.CurrentMoney, originalLevel = stats.KnifePouchLevel, originalKnives = manager.knifeNum;
        var originalDiscoveries = new GameSaveData(); save.Discoveries.Capture(originalDiscoveries);
        var root = new GameObject("Temporary knife pouch UI check");
        var smith = root.AddComponent<BlacksmithUI>();
        Knife knife = null;
        try
        {
            stats.RestoreKnifePouchLevel(0);
            save.Discoveries.Restore(null);
            var upgrade = catalog.Get(1);
            Check(upgrade.TryGetCosts(out var costs), "Invalid first-stage costs");
            inventory.items = costs.Select(c => new InventorySlot { item = c.Key, count = c.Value }).ToList();
            Check(!catalog.TryPlan(2, stats, save.Discoveries, 100000, inventory.items, out _, out _), "Skipped first upgrade");
            Set(smith, "recipes", Get(liveSmith, "recipes")); Set(smith, "inventory", inventory); Set(smith, "money", money);
            Call(smith, "Build", new object[] { null }); Call(smith, "SwitchKnifePouch");
            var button = root.GetComponentsInChildren<Button>().Single(b => b.name == "Forge");
            money.RestoreMoney(upgrade.price - 1);
            Call(smith, "Refresh", new object[] { null });
            Check(!button.interactable, "Insufficient money enabled button");
            var sameItems = inventory.items;
            button.onClick.Invoke();
            Check(ReferenceEquals(inventory.items, sameItems) && stats.KnifePouchLevel == 0 && money.CurrentMoney == upgrade.price - 1,
                "Failed purchase changed state");
            money.RestoreMoney(upgrade.price);
            inventory.items[0].count--;
            Check(!catalog.TryPlan(1, stats, save.Discoveries, money.CurrentMoney, inventory.items, out _, out _), "Missing material accepted");
            inventory.items[0].count++;

            // 칼 한 개가 비행 중인 상태에서 구매해도 기존 칼까지 중복 지급하면 안 됩니다.
            knife = manager.pool.Get(0).GetComponent<Knife>();
            knife.transform.position = manager.player.transform.position;
            knife.Init(Vector2.right);
            manager.knifeNum = Mathf.Max(0, stats.BaseKnifeCount - 1);
            Call(smith, "Refresh", new object[] { null });
            Check(button.interactable, "Valid purchase disabled");
            button.onClick.Invoke();
            Check(stats.KnifePouchLevel == 1 && manager.MaxKnifeCount == stats.BaseKnifeCount + 1 &&
                manager.knifeNum == stats.BaseKnifeCount && money.CurrentMoney == 0 && inventory.items.Count == 0, "First purchase transaction");
            knife.KnifeCollect(); knife.KnifeCollect();
            Check(manager.knifeNum == manager.MaxKnifeCount, "Knife recovery duplicated/lost capacity");
            button.onClick.Invoke();
            Check(stats.KnifePouchLevel == 1 && money.CurrentMoney == 0, "Duplicate purchase charged again");

            var second = catalog.Get(2);
            Check(second.TryGetCosts(out var secondCosts), "Invalid second-stage costs");
            inventory.items = secondCosts.Select(c => new InventorySlot { item = c.Key, count = c.Value }).ToList();
            money.RestoreMoney(second.price);
            Call(smith, "SwitchKnifePouch");
            Check(!button.interactable, "New cave requirement bypassed");
            Check(!catalog.TryPlan(2, stats, save.Discoveries, money.CurrentMoney, inventory.items, out _, out _), "Unexplored upgrade accepted");
            save.Discoveries.DiscoverLocation(second.requiredLocation.Id);
            Call(smith, "Refresh", new object[] { null });
            Check(button.interactable, "Exploration did not unlock upgrade");
            button.onClick.Invoke();
            Check(stats.KnifePouchLevel == 2 && manager.MaxKnifeCount == stats.BaseKnifeCount + 2 &&
                manager.knifeNum == manager.MaxKnifeCount && money.CurrentMoney == 0 && inventory.items.Count == 0, "Second purchase transaction");
            Check(!button.interactable, "Completed upgrade still purchasable");

            var data = (GameSaveData)Call(save, "Capture");
            Check(data.knifePouchLevel == 2, "Save capture missed upgrade");
            var restored = JsonUtility.FromJson<GameSaveData>(JsonUtility.ToJson(data));
            Call(save, "Validate", restored);
            stats.RestoreKnifePouchLevel(0); manager.knifeNum = 0;
            Call(save, "RestoreKnifePouch", restored);
            Check(stats.KnifePouchLevel == 2 && manager.knifeNum == stats.BaseKnifeCount + 2, "Save restore lost capacity/refill");
            restored.knifePouchLevel = 3;
            bool rejected = false;
            try { Call(save, "Validate", restored); } catch (TargetInvocationException) { rejected = true; }
            Check(rejected, "Invalid saved level accepted");
            var legacy = JsonUtility.FromJson<GameSaveData>("{\"version\":1}");
            Call(save, "RestoreKnifePouch", legacy);
            Check(stats.KnifePouchLevel == 0 && manager.knifeNum == stats.BaseKnifeCount, "Old save should restore unmodified knife pouch");

            CheckDeathPersistence();
            // 리뷰용 UI만 남기고 실제 플레이 상태는 finally에서 복구합니다.
            stats.RestoreKnifePouchLevel(1);
            inventory.items = secondCosts.Select(c => new InventorySlot { item = c.Key, count = c.Value }).ToList();
            money.RestoreMoney(5000); Call(smith, "SwitchKnifePouch");
            Canvas.ForceUpdateCanvases(); Call(smith, "Fit");
            foreach (var action in root.GetComponentsInChildren<Button>()) action.interactable = false;
            Debug.Log("Knife pouch checks PASS: UI purchases 1/2, exact materials/money, exploration lock, sequence/max/duplicate guards, in-flight knife recovery, save capture/validate/JSON/legacy restore, death/revive persistence. No save file written.");
            // 다음 정상 렌더 프레임에 캡처합니다. 에디터 PlayerLoop를 강제로 재진입시키지 않습니다.
            System.IO.Directory.CreateDirectory("Temp/EquipmentChecks");
            ScreenCapture.CaptureScreenshot("Temp/EquipmentChecks/knife-pouch-ui.png");
        }
        catch { UnityEngine.Object.Destroy(root); throw; }
        finally
        {
            if (knife != null && knife.gameObject.activeSelf) knife.KnifeCollect();
            inventory.items = originalItems;
            stats.RestoreKnifePouchLevel(originalLevel); manager.knifeNum = originalKnives;
            money.RestoreMoney(originalMoney); save.Discoveries.Restore(originalDiscoveries);
            inventory.SendMessage("RefreshInventoryUI", SendMessageOptions.DontRequireReceiver);
        }
    }

    private static void CheckDeathPersistence()
    {
        var go = new GameObject("Isolated pouch death check");
        try
        {
            var stats = go.AddComponent<PlayerStats>();
            stats.RestoreKnifePouchLevel(2);
            var health = go.AddComponent<PlayerHealth>();
            health.TakeDamage(100000);
            Check(health.IsDead && stats.KnifePouchLevel == 2, "Death reset permanent upgrade");
            health.Revive();
            Check(!health.IsDead && stats.KnifePouchLevel == 2, "Revive reset permanent upgrade");
        }
        finally { UnityEngine.Object.Destroy(go); }
    }
    private static object Get(object target, string name) => target.GetType().GetField(name, Private).GetValue(target);
    private static void Set(object target, string name, object value) => target.GetType().GetField(name, Private).SetValue(target, value);
    private static object Call(object target, string name, params object[] args) => target.GetType().GetMethod(name, Private).Invoke(target, args);
    private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
