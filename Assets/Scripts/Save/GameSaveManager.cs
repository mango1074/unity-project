using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

[DefaultExecutionOrder(-10000)]
[DisallowMultipleComponent]
public sealed partial class GameSaveManager : MonoBehaviour
{
    public const int SlotCount = 3;
    public static GameSaveManager Instance { get; private set; }
    public static bool BlocksGameplayInput => Instance != null && Instance.MenuVisible;
    [SerializeField] private SaveAssetCatalog itemCatalog;
    [SerializeField] private string gameplayScene = TavernUiTheme.MainScenePath;
    [SerializeField] private string saveFileName = "game-save.json";
    [SerializeField] private bool separateEditorSaves = true;
    [SerializeField] private Tilemap revisedTownGround;
    [SerializeField] private Transform revisedTownArrival;
    [SerializeField] private Rect previousTownBounds;
    private readonly Dictionary<string, ItemPickup> initialPickups = new Dictionary<string, ItemPickup>();
    private InventoryManager inventory;
    private PlayerFoodHolder holder;
    private GameSaveMenu menu;
    private bool hasSession, busy, startedOnce, menuVisible = true;
    private float previousTimeScale = 1;
    private string notice = "새 게임을 시작하거나 저장한 게임을 이어서 할 수 있어요.";
    public DiscoveryJournal Discoveries { get; } = new DiscoveryJournal();
    internal SaveAssetCatalog Catalog => itemCatalog;
    public bool MenuVisible => menuVisible;
    public bool IsBusy => busy;
    public bool HasSession => hasSession;
    internal bool FirstDayGuideFinished { get; set; }
    public string Notice => notice;
    public int CurrentSlot { get; private set; }
    public string SavePath => CurrentSlot > 0 ? GetSlotPath(CurrentSlot) : null;

    public string GetSlotPath(int slot)
    {
        string name = System.IO.Path.GetFileName(saveFileName);
        if (slot != 1) name = System.IO.Path.GetFileNameWithoutExtension(name) + "-slot-" + slot + System.IO.Path.GetExtension(name);
        return System.IO.Path.Combine(Application.persistentDataPath, "Saves",
            Application.isEditor && separateEditorSaves ? "Editor" : "Game", name);
    }

    internal bool SlotHasFiles(int slot)
    {
        string path = GetSlotPath(slot);
        return System.IO.File.Exists(path) || System.IO.File.Exists(path + ".bak");
    }

    public bool TryReadSlot(int slot, out GameSaveData data, out string message)
    {
        if (slot < 1 || slot > SlotCount)
        { data = null; message = "슬롯 번호가 올바르지 않습니다."; return false; }
        if (!EnsureItemCatalog())
        { data = null; message = "저장용 아이템 목록을 찾을 수 없습니다."; return false; }
        return GameSaveStore.TryRead(GetSlotPath(slot), Validate, out data, out message);
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        transform.SetParent(null, true);
        DontDestroyOnLoad(gameObject);
        previousTimeScale = Time.timeScale > 0 ? Time.timeScale : 1;
        Time.timeScale = 0;
    }

    private void Start()
    {
        BindScene();
        menu = gameObject.AddComponent<GameSaveMenu>();
        menu.Initialize(this);
        ShowMainMenu();
    }

    private bool EnsureItemCatalog()
    {
#if UNITY_EDITOR
        if (itemCatalog == null)
            itemCatalog = UnityEditor.AssetDatabase.LoadAssetAtPath<SaveAssetCatalog>(SaveAssetCatalog.EditorAssetPath);
#endif
        return itemCatalog != null;
    }

    private void BindScene()
    {
        EnsureItemCatalog();
        inventory = FindAnyObjectByType<InventoryManager>();
        holder = Manager.Instance != null && Manager.Instance.player != null
            ? Manager.Instance.player.GetComponentInChildren<PlayerFoodHolder>(true) : null;
        initialPickups.Clear();
        foreach (var pickup in FindObjectsByType<ItemPickup>(FindObjectsInactive.Include))
            initialPickups[ObjectPath(pickup.transform)] = pickup;
        if (inventory != null) inventory.enabled = !menuVisible;
    }

    private void Update()
    {
        if (NpcDialogueUI.BlocksWorldInput || StorageChestUI.BlocksWorldInput) return;
        if (busy || menu == null || Keyboard.current == null) return;
        var keyboard = Keyboard.current;
        if (menuVisible)
        {
            if (keyboard.escapeKey.wasPressedThisFrame) menu.CancelOrResume();
            return;
        }
        if (keyboard.f5Key.wasPressedThisFrame) SaveGame();
        else if (keyboard.f9Key.wasPressedThisFrame && CanOpenMenu())
        {
            ShowPauseMenu();
            menu.ConfirmLoad();
        }
        else if (keyboard.escapeKey.wasPressedThisFrame && CanOpenMenu()) ShowPauseMenu();
    }

    private void LateUpdate()
    {
        if (!menuVisible) return;
        Time.timeScale = 0;
        if (Manager.Instance != null) Manager.Instance.isInteracting = true;
    }

    private bool CanOpenMenu() => Manager.Instance != null && !Manager.Instance.isInteracting &&
        !(DailyReportManager.Instance != null && DailyReportManager.Instance.IsClosingOrShowing);

    public void ShowMainMenu()
    {
        if (busy) return;
        SetMenuVisible(true);
        menu?.ShowMain();
    }

    public void ShowPauseMenu()
    {
        if (busy || !hasSession) return;
        if (!menuVisible && !CanOpenMenu()) { SetNotice("열려 있는 조리/상호작용 화면을 먼저 닫아 주세요."); return; }
        SetMenuVisible(true);
        menu.ShowPause();
    }

    private void SetMenuVisible(bool value, float? resumeTimeScale = null)
    {
        if (value && !menuVisible) previousTimeScale = resumeTimeScale ?? Time.timeScale;
        menuVisible = value;
        Time.timeScale = value ? 0 : previousTimeScale;
        if (Manager.Instance != null) Manager.Instance.isInteracting = value;
        if (inventory != null) inventory.enabled = !value;
        if (!value) menu?.Hide();
    }

    public void ResumeGame()
    {
        if (!busy && hasSession) SetMenuVisible(false);
    }

    public void NewGame()
    {
        if (busy) return;
        if (!startedOnce)
        {
            StartCoroutine(StartNewSession());
            return;
        }
        if (CanReloadGameplayScene()) StartCoroutine(ReloadGame(null));
    }

    private IEnumerator StartNewSession()
    {
        busy = true;
        startedOnce = true;
        hasSession = false;
        CurrentSlot = 0;
        FirstDayGuideFinished = false;
        RecipeBookManager.Instance?.RestoreSaveJson(null);

        var opening = FindAnyObjectByType<OpeningStory>();
        if (opening != null && opening.PlaysOnNewGame)
        {
            menu.Hide();
            yield return opening.PlayOpening();
        }

        hasSession = true;
        busy = false;
        SetMenuVisible(false);
    }

    public void LoadGame(int slot) => TryLoadGame(slot);

    internal bool TryLoadFromJournal(int slot, JournalMenu journal)
    {
        if (!CanUseJournalSlot(journal)) return false;
        return TryLoadGame(slot, journal.ResumeTimeScale);
    }

    private bool TryLoadGame(int slot, float? resumeTimeScale = null)
    {
        if (busy) return false;
        if (!TryReadSlot(slot, out GameSaveData data, out string message))
        {
            SetNotice("불러오기 실패: " + message);
            return false;
        }
        if (!CanReloadGameplayScene()) return false;
        SetNotice(message);
        StartCoroutine(ReloadGame(data, message, slot, resumeTimeScale));
        return true;
    }

    public bool SaveGame()
    {
        if (CurrentSlot > 0) return SaveGame(CurrentSlot);
        if (!CanSave(null)) return false;

        SetMenuVisible(true);
        menu.ShowQuickSaveSlots();
        return false;
    }

    public bool SaveGame(int slot) => SaveGame(slot, null);

    internal bool SaveFromJournal(int slot, JournalMenu journal) =>
        CanUseJournalSlot(journal) && SaveGame(slot, journal);

    private bool CanUseJournalSlot(JournalMenu journal)
    {
        if (busy) SetNotice("이미 저장 또는 불러오기를 처리하고 있어요.");
        else if (!hasSession) SetNotice("게임을 시작한 뒤 저장하거나 불러올 수 있어요.");
        else if (menuVisible || journal == null || !journal.OwnsSavePage)
            SetNotice("세이브 · 로드 탭을 다시 열고 시도해 주세요.");
        else return true;
        return false;
    }

    private bool CanSave(JournalMenu journal)
    {
        if (busy || !hasSession) { SetNotice("게임을 시작한 뒤 저장할 수 있어요."); return false; }
        if (Manager.Instance == null || Manager.Instance.player == null ||
            (!menuVisible && Manager.Instance.isInteracting && (journal == null || !journal.OwnsSavePage)) ||
            Manager.Instance.isAttacking || Manager.Instance.isKnifeStuck ||
            Manager.Instance.Vitality == null || Manager.Instance.Vitality.IsDead ||
            (DailyReportManager.Instance != null && DailyReportManager.Instance.IsClosingOrShowing))
        { SetNotice("조리·상호작용·전투·마감 정산을 끝낸 뒤 저장해 주세요."); return false; }
        if (holder != null && holder.HasItem && holder.HeldItem == null)
        { SetNotice("이전 FoodData 방식의 음식은 내려놓은 뒤 저장해 주세요."); return false; }
        if (!EnsureItemCatalog())
        { SetNotice("저장용 아이템 목록을 찾을 수 없습니다."); return false; }
        return true;
    }

    private bool SaveGame(int slot, JournalMenu journal)
    {
        if (slot < 1 || slot > SlotCount) { SetNotice("슬롯 번호가 올바르지 않습니다."); return false; }
        if (!CanSave(journal)) return false;
        try
        {
            GameSaveStore.Write(GetSlotPath(slot), Capture(), Validate);
            CurrentSlot = slot;
            SetNotice($"슬롯 {slot} 저장 완료 · " + DateTime.Now.ToString("HH:mm:ss"));
            return true;
        }
        catch (Exception exception) { SetNotice("저장 실패: " + exception.Message); return false; }
    }

    public void SetNotice(string message)
    {
        notice = message;
        menu?.RefreshNotice();
    }

    private bool CanReloadGameplayScene()
    {
        if (Application.CanStreamedLevelBeLoaded(gameplayScene)) return true;
        SetNotice($"{System.IO.Path.GetFileNameWithoutExtension(gameplayScene)} 씬을 Build Profiles의 Scene List에 추가해 주세요.");
        return false;
    }

    private IEnumerator ReloadGame(GameSaveData data, string loadMessage = null, int slot = 1, float? resumeTimeScale = null)
    {
        busy = true;
        startedOnce = true;
        SetMenuVisible(true, resumeTimeScale);
        menu.ShowLoading();
        var operation = SceneManager.LoadSceneAsync(gameplayScene, LoadSceneMode.Single);
        operation.allowSceneActivation = false;
        while (operation.progress < 0.9f) yield return null;
        // 기존 싱글턴을 남겨 두면 새 씬의 Manager가 중복으로 판단되어 삭제됩니다.
        if (Manager.Instance != null) Destroy(Manager.Instance.gameObject);
        if (TimeManager.Instance != null) Destroy(TimeManager.Instance.gameObject);
        if (StoreRatingManager.Instance != null) Destroy(StoreRatingManager.Instance.gameObject);
        yield return null;
        if (data == null) Discoveries.Restore(null);
        operation.allowSceneActivation = true;
        while (!operation.isDone) yield return null;
        yield return null;
        BindScene();
        if (data == null)
        {
            yield return StartNewSession();
            SetNotice("새 게임을 시작했습니다.");
            yield break;
        }

        try
        {
            Restore(data);
            CurrentSlot = slot;
            hasSession = true;
            busy = false;
            SetMenuVisible(false);
            SetNotice($"슬롯 {slot} 불러오기 완료." +
                (loadMessage != null && loadMessage.Contains("백업") ? " 이전 백업에서 복원했습니다." : ""));
        }
        catch (Exception exception)
        {
            busy = false;
            hasSession = false;
            SetNotice("복원 중 문제가 생겼습니다: " + exception.Message);
            menu.ShowMain();
        }
    }

    private SavedItem Pack(Item item, DishGrade grade = DishGrade.None, int adjustment = 0, int count = 1) =>
        item == null ? null : new SavedItem { hasItem = true, id = itemCatalog.GetId(item), grade = grade, adjustment = adjustment, count = count };

    private GameSaveData Capture()
    {
        var expansion = StoreExpansionManager.Instance;
        var progression = PlayerProgression.Current;
        var clock = TimeManager.Instance;
        var data = new GameSaveData
        {
            savedAtUtc = DateTime.UtcNow.ToString("O"), scenePath = gameplayScene,
            money = MoneyManager.Instance.CurrentMoney, stage = expansion.CurrentStage,
            tables = expansion.PurchasedTableCount, tools = expansion.PurchasedCookingToolCount,
            stovePurchasedFirst = expansion.StovePurchasedFirst,
            guests = CaptureGuests(),
            expansionProgress = expansion.CaptureExpansionProgress(),
            upgradeLevels = new int[expansion.CookingToolCount], playerPosition = progression.transform.position,
            health = Manager.Instance.Vitality.Current, progression = progression.CaptureProgression(),
            knifePouchLevel = Manager.Instance.Stats.KnifePouchLevel,
            combatSkills = progression.Combat.Capture(),
            skills = progression.Skills.CaptureState(), equipment = new string[4],
            heldItem = Pack(holder.HeldItem, holder.HeldDishGrade, holder.HeldPriceAdjustment),
            trayItem = Pack(holder.TrayDish?.item, holder.TrayDish?.dishGrade ?? DishGrade.None, holder.TrayDish?.priceAdjustment ?? 0),
            menuService = StoreManager.Instance?.CaptureMenuService(),
            staff = StoreManager.Instance?.Staff?.Capture(),
            dailyMenuRecipeIds = StoreManager.Instance?.CaptureDailyMenu(),
            dailyMenuConfirmed = StoreManager.Instance != null && StoreManager.Instance.DailyMenuConfirmed,
            firstDayGuideFinished = FirstDayGuideFinished,
            recipeBook = RecipeBookManager.Instance.CaptureSaveJson(), minute = clock.CurrentMinute, hour = clock.CurrentHour,
            day = clock.CurrentDay, month = clock.CurrentMonth, season = (int)clock.CurrentSeason, year = clock.CurrentYear,
            sleepFatigueMinutes = clock.SleepFatigueStatus.RemainingMinutes,
            sleepFatiguePercent = clock.SleepFatigueStatus.PenaltyPercent,
            minutesAwake = clock.MinutesAwake,
            ratingHistory = StoreRatingManager.Instance.CaptureHistory(),
            earlyClosePenalty = StoreRatingManager.Instance.EarlyClosePenalty,
            dailyReport = DailyReportManager.Instance != null ? DailyReportManager.Instance.CaptureState() : new DailyReportSaveData()
        };
        data.tablePlacements = expansion.CaptureTablePlacements();
        data.tableStyles = expansion.CaptureTableStyles();
        data.storeTileEdits = expansion.CaptureInteriorTiles();
        data.cookingToolPlacements = expansion.CaptureCookingToolPlacements();
        data.testCookingTools = expansion.CaptureTestCookingTools();
        data.storeRelocations = expansion.CaptureRelocations();
        data.skippedExpansionTiles = expansion.SkippedExpansionTiles;
        var counter = expansion.PlacementMode?.ServingCounter;
        if (counter != null)
            data.servingCounterItem = Pack(counter.CurrentItem, counter.CurrentDishGrade, counter.CurrentPriceAdjustment);
        data.chests = CaptureStorageChests();
        data.cookingJobs = CaptureCookingJobs();
        Discoveries.Capture(data);
        for (int i = 0; i < data.upgradeLevels.Length; i++) data.upgradeLevels[i] = CookingToolUpgradeManager.Instance.GetLevel(i);
        for (int i = 0; i < 4; i++) data.equipment[i] = itemCatalog.GetId(EquipmentManager.Instance.GetEquipped((EquipmentSlotType)i));
        foreach (InventorySlot slot in inventory.items)
        {
            if (slot == null || slot.item == null || slot.count <= 0) continue;
            var entry = Pack(slot.item, slot.dishGrade, slot.priceAdjustment, slot.count);
            entry.inventoryPosition = slot.displayPosition;
            data.inventory.Add(entry);
        }
        var consumer = progression.GetComponent<PlayerFoodConsumer>();
        var sources = new HashSet<string>();
        if (consumer != null && consumer.Foods != null)
            foreach (FoodBuffData food in consumer.Foods)
                if (food != null && food.food != null && sources.Add("Food:" + food.food.itemId))
                {
                    float remaining = Manager.Instance.Stats.GetRemainingSeconds("Food:" + food.food.itemId);
                    if (remaining > 0 && !float.IsInfinity(remaining))
                        data.foodBuffs.Add(new SavedFoodBuff { itemId = itemCatalog.GetId(food.food), remaining = remaining });
                }
        foreach (TableSlot table in expansion.GetAvailableTableSlots())
            if (table != null) data.tableItems.Add(new SavedTable
            {
                path = ObjectPath(table.transform, expansion.ActiveLayout.transform),
                item = Pack(table.CurrentItem, table.CurrentDishGrade, table.CurrentPriceAdjustment)
            });
        var initialObjects = new HashSet<ItemPickup>();
        foreach (var pair in initialPickups)
        {
            if (pair.Value == null || pair.Value.HasBeenPickedUp) data.removedPickups.Add(pair.Key);
            else initialObjects.Add(pair.Value);
        }
        foreach (var pickup in FindObjectsByType<ItemPickup>(FindObjectsInactive.Include))
            if (!initialObjects.Contains(pickup) && !pickup.HasBeenPickedUp && pickup.ItemToGive != null)
                data.drops.Add(new SavedDrop { position = pickup.transform.position,
                    item = Pack(pickup.ItemToGive, pickup.Grade, pickup.PriceAdjustment, pickup.Quantity) });
        return data;
    }

    private Vector3 ResolveSavedPlayerPosition(Vector3 position, Transform player)
    {
        bool checkPreviousTown = revisedTownGround != null && revisedTownArrival != null &&
            previousTownBounds.Contains(position);
        bool checkStoreExterior = CLickTeleport.TryGetStoreExterior(out var exteriorWall, out var outsideDoor);
        if (!checkPreviousTown && !checkStoreExterior) return position;
        if (checkPreviousTown && !revisedTownGround.HasTile(revisedTownGround.WorldToCell(position)))
            return revisedTownArrival.position;

        var body = player.GetComponent<BoxCollider2D>();
        if (body == null) return position;
        var center = position + player.TransformVector(body.offset);
        var scale = new Vector2(Mathf.Abs(player.lossyScale.x), Mathf.Abs(player.lossyScale.y));
        var size = Vector2.Scale(body.size, scale) * 0.9f;
        Physics2D.SyncTransforms();
        foreach (var collider in Physics2D.OverlapBoxAll(center, size, player.eulerAngles.z))
        {
            if (collider.isTrigger) continue;
            if (checkStoreExterior && collider == exteriorWall) return outsideDoor;
            if (collider is BoxCollider2D && WorkshopRoom.RecoveryForExterior(collider) is Transform workshopDoor)
                return workshopDoor.position;
            if (checkPreviousTown && (collider is TilemapCollider2D || collider is CompositeCollider2D))
                return revisedTownArrival.position;
        }
        return position;
    }

    internal const string RetiredChefToqueSaveId = "05929c6990e2a9e48af0f9ec1fbc9581";
    private const int RetiredChefToqueItemId = 2102;

    private static bool IsRetiredChefToque(SavedItem item) => item?.id == RetiredChefToqueSaveId;

    private static void RemoveRetiredChefToque(GameSaveData data)
    {
        if (!TavernUiTheme.IsMainScene(data.scenePath)) return;

        data.inventory.RemoveAll(IsRetiredChefToque);
        if (IsRetiredChefToque(data.heldItem)) data.heldItem = null;
        for (int i = 0; i < data.equipment.Length; i++)
            if (data.equipment[i] == RetiredChefToqueSaveId) data.equipment[i] = null;
        if (data.chests != null)
            foreach (var chest in data.chests) chest.items.RemoveAll(IsRetiredChefToque);
        data.tableItems.RemoveAll(table => IsRetiredChefToque(table.item));
        data.drops.RemoveAll(drop => IsRetiredChefToque(drop.item));
        data.discoveredItems?.RemoveAll(itemId => itemId == RetiredChefToqueItemId);
    }

    private void Restore(GameSaveData data)
    {
        RemoveRetiredChefToque(data);
        Discoveries.Restore(data);
        FirstDayGuideFinished = data.firstDayGuideFinished;
        var expansion = StoreExpansionManager.Instance;
        expansion.RestoreState(data.stage, data.tables, data.tools, data.stovePurchasedFirst);
        expansion.RestoreTablePlacements(data.tablePlacements);
        expansion.RestoreTableStyles(data.tableStyles);
        expansion.RestoreStoreDesign(data.storeTileEdits, data.cookingToolPlacements);
        expansion.RestoreTestCookingTools(data.testCookingTools);
        expansion.RestoreRelocations(data.storeRelocations, data.skippedExpansionTiles);
        CookingToolUpgradeManager.Instance.RestoreLevels(data.upgradeLevels);
        MoneyManager.Instance.RestoreMoney(data.money);
        var progression = PlayerProgression.Current;
        Vector3 playerPosition = ResolveSavedPlayerPosition(data.playerPosition, progression.transform);
        progression.transform.position = playerPosition;
        var body = progression.GetComponent<Rigidbody2D>();
        if (body != null) { body.position = playerPosition; body.linearVelocity = Vector2.zero; body.angularVelocity = 0; }
        progression.RestoreProgression(data.progression);
        progression.Combat.Restore(data.combatSkills);
        RestoreKnifePouch(data);
        var equipped = new Item[4];
        for (int i = 0; i < 4; i++) equipped[i] = itemCatalog.Resolve(data.equipment[i]);
        EquipmentManager.Instance.RestoreEquipment(equipped);
        inventory.items.Clear();
        foreach (SavedItem entry in data.inventory)
        {
            var item = itemCatalog.Resolve(entry.id);
            inventory.items.Add(new InventorySlot
            {
                item = item, count = Mathf.Min(entry.count, ItemStackTransfer.MaxStackCount),
                dishGrade = entry.grade, priceAdjustment = entry.adjustment,
                displayPosition = entry.inventoryPosition
            });
            Discoveries.Discover(item);
        }
        inventory.NotifyItemsChanged();
        RestoreStorageChests(data.chests);
        holder.TryTakeItem(out _);
        holder.TryTakeFood(out _);
        if (data.heldItem != null && data.heldItem.hasItem) holder.TryHoldItem(itemCatalog.Resolve(data.heldItem.id), data.heldItem.grade, data.heldItem.adjustment);
        var consumer = progression.GetComponent<PlayerFoodConsumer>();
        foreach (SavedFoodBuff buff in data.foodBuffs)
            if (consumer != null && consumer.Foods != null)
                foreach (FoodBuffData effect in consumer.Foods)
                    if (effect != null && effect.food == itemCatalog.Resolve(buff.itemId))
                    { Manager.Instance.Stats.SetModifier("Food:" + effect.food.itemId, effect.bonus, buff.remaining); break; }
        Manager.Instance.Vitality.RestoreHealth(data.health);
        progression.Skills.RestoreState(data.skills);
        RecipeBookManager.Instance.RestoreSaveJson(data.recipeBook);
        StoreRatingManager.Instance.RestoreHistory(data.ratingHistory, data.earlyClosePenalty);
        // 개장 이벤트가 정산 정보를 초기화하므로 날짜/시간을 먼저, 당일 실적을 나중에 복원합니다.
        TimeManager.Instance.LoadTime(data.minute, data.hour, data.day, data.month, (Season)data.season, data.year);
        TimeManager.Instance.RestoreSleepFatigue(new SleepFatigue(data.sleepFatigueMinutes, data.sleepFatiguePercent));
        TimeManager.Instance.RestoreMinutesAwake(data.minutesAwake);
        StoreManager.Instance?.RestoreDailyMenu(data.dailyMenuRecipeIds, data.dailyMenuConfirmed, data.menuService);
        expansion.RestoreExpansionProgress(data.expansionProgress);
        TimeManager.Instance.SetPaused(false);
        DailyReportManager.Instance?.RestoreState(data.dailyReport);
        var counterItem = data.servingCounterItem;
        var counterDish = counterItem?.hasItem == true ? itemCatalog.Resolve(counterItem.id) : null;
        var staff = StoreManager.Instance?.Staff;
        bool staffCounterRestored = false;
        if (staff != null)
        {
            var staffDish = data.staff != null ? counterDish : null;
            staff.Restore(data.staff, staffDish, counterItem?.grade ?? DishGrade.None, counterItem?.adjustment ?? 0);
            staffCounterRestored = staffDish != null && staff.Counter?.CurrentItem == staffDish;
        }
        else expansion.PlacementMode?.ServingCounter?.RestoreItem(counterDish,
            counterItem?.grade ?? DishGrade.None, counterItem?.adjustment ?? 0);
        holder.TakeTrayDish();
        var tray = data.trayItem;
        bool returnTrayDish = tray?.hasItem == true &&
            !holder.TryLoadTray(itemCatalog.Resolve(tray.id), tray.grade, tray.adjustment);
        RestoreCookingJobs(data.cookingJobs ?? data.ovenJobs);
        foreach (TableSlot table in expansion.GetAvailableTableSlots())
        {
            string path = ObjectPath(table.transform, expansion.ActiveLayout.transform);
            SavedTable saved = data.tableItems.Find(t => t.path == path);
            SavedItem entry = saved?.item;
            if (entry != null && !entry.hasItem) entry = null;
            table.RestoreItem(entry != null ? itemCatalog.Resolve(entry.id) : null, entry?.grade ?? DishGrade.None, entry?.adjustment ?? 0);
        }
        RestoreGuests(data.guests);
        foreach (string path in data.removedPickups)
            if (initialPickups.TryGetValue(path, out ItemPickup pickup) && pickup != null) Destroy(pickup.gameObject);
        foreach (SavedDrop drop in data.drops)
            RestoreDroppedItem(drop.position, itemCatalog.Resolve(drop.item.id), drop.item.grade, drop.item.adjustment, drop.item.count);
        RecoverLegacyPreparedDishes(data, staffCounterRestored);
        if (returnTrayDish) RecoverStoredDish(tray, playerPosition + Vector3.left * 0.65f);
        Physics2D.SyncTransforms();
    }

    private void RestoreDroppedItem(Vector3 position, Item item, DishGrade grade, int adjustment, int quantity)
    {
        var root = new GameObject(item.itemName + " (Dropped)");
        root.transform.position = position;
        int layer = LayerMask.NameToLayer("Interactable");
        if (layer >= 0) root.layer = layer;
        var sprite = root.AddComponent<SpriteRenderer>();
        sprite.sprite = item.icon;
        sprite.sortingOrder = 20;
        root.AddComponent<BoxCollider2D>().isTrigger = true;
        root.AddComponent<ItemPickup>().Initialize(inventory, item, grade, adjustment, quantity);
    }

    private void RestoreKnifePouch(GameSaveData data)
    {
        Manager.Instance.Stats.RestoreKnifePouchLevel(data.knifePouchLevel);
        Manager.Instance.knifeNum = Manager.Instance.MaxKnifeCount;
    }

    private void Validate(GameSaveData data)
    {
        Require(itemCatalog != null && inventory != null && StoreExpansionManager.Instance != null, "저장 시스템이 준비되지 않았습니다.");
        Require(data != null && data.version == 1 && data.scenePath == gameplayScene, "다른 씬 또는 지원하지 않는 저장 버전입니다.");
        Require(DiscoveryJournal.IsForgeProgressValid(data.regionalBossClears, data.epicCraftRewardsUsed), "보스 제작 보상 정보가 올바르지 않습니다.");
        Require(data.money >= 0 && StoreExpansionManager.Instance.CanRestoreState(data.stage, data.tables, data.tools), "가게 저장 정보가 올바르지 않습니다.");
        Require(data.knifePouchLevel >= 0 && data.knifePouchLevel <= KnifePouchUpgradeCatalog.MaxLevel,
            "칼집 확장 단계가 올바르지 않습니다.");
        Require(StoreExpansionManager.Instance.CanRestoreExpansionProgress(data.expansionProgress, data.stage,
            data.year, data.season, data.month, data.day), "증축 납품 또는 공사 정보가 올바르지 않습니다.");
        Require(data.upgradeLevels != null && data.upgradeLevels.Length == StoreExpansionManager.Instance.CookingToolCount, "조리 도구 목록이 변경되었습니다.");
        Require(!data.stovePurchasedFirst || data.tools == 1 && StoreExpansionManager.Instance.CanBuyStoveFirst,
            "화로 구매 기록이 올바르지 않습니다.");
        for (int i = 0; i < data.upgradeLevels.Length; i++)
            Require(data.upgradeLevels[i] >= 0 && data.upgradeLevels[i] <= 3 &&
                (StoreExpansionManager.WasToolPurchased(i, data.tools, data.stovePurchasedFirst) || data.upgradeLevels[i] == 0),
                "도구 강화 정보가 올바르지 않습니다.");
        Require(Finite(data.playerPosition.x) && Finite(data.playerPosition.y) && Finite(data.playerPosition.z) && Finite(data.health) && data.health > 0, "플레이어 저장 정보가 올바르지 않습니다.");
        var p = data.progression;
        Require(p != null && p.availablePoints >= 0 && p.consecutiveFailures >= 0 && p.HasSupportedLayout, "스탯 정보가 올바르지 않습니다.");
        for (int s = 0; s < p.invested.Length; s++)
        {
            Require(p.invested[s] >= 0 && p.invested[s] <= PlayerProgression.MaxStatPoints, "스탯 투자 상한을 초과했습니다.");
            for (int tier = 0; tier < 5; tier++)
            {
                int choice = p.choices[s * 5 + tier];
                Require(choice >= -1 && choice <= 1 && (choice == -1 ||
                    (PlayerSkillCatalog.HasSkills((InvestableStat)s) && p.invested[s] >= (tier + 1) * 10)), "스킬 선택 정보가 올바르지 않습니다.");
            }
        }
        var skills = data.skills;
        Require(skills != null && skills.remaining != null && skills.remaining.Length == 7 && skills.recipeRotation != null && skills.recipeRotation.Count <= 10000, "스킬 상태가 올바르지 않습니다.");
        foreach (float value in skills.remaining) Require(Finite(value) && value >= 0, "스킬 대기 시간이 올바르지 않습니다.");
        Require(Finite(skills.shield) && skills.shield >= 0 && Finite(skills.sinceLastHit) && skills.sinceLastHit >= 0 && Finite(skills.stationaryElapsed) && skills.stationaryElapsed >= 0 &&
            skills.expansionCredit >= 0 && skills.expansionCredit <= 1000 && skills.upgradeCredit >= 0 && skills.upgradeCredit <= 1000 && skills.expansionInvestment >= 0 &&
            skills.repeatCount >= 0 && skills.cookingCount >= 0 && skills.tablePurchases >= 0 && skills.saleCount >= 0, "스킬 누적 기록이 올바르지 않습니다.");
        Require(data.inventory != null && data.inventory.Count <= inventory.MaxSlotCount && data.equipment != null && data.equipment.Length == 4, "인벤토리 정보가 올바르지 않습니다.");
        ValidateStorageChests(data.chests);
        Require(StoreExpansionManager.Instance.CanRestoreTestCookingTools(data.testCookingTools),
            "테스트 조리 도구 배치 정보가 올바르지 않습니다.");
        ValidateCookingJobs(data.cookingJobs ?? data.ovenJobs, data.testCookingTools);
        foreach (SavedItem entry in data.inventory) ValidateItem(entry);
        if (data.heldItem != null && data.heldItem.hasItem) { ValidateItem(data.heldItem); Require(data.heldItem.count == 1, "손에 든 아이템 수량이 올바르지 않습니다."); }
        for (int i = 0; i < 4; i++)
        {
            if (string.IsNullOrEmpty(data.equipment[i])) continue;
            Item item = itemCatalog.Resolve(data.equipment[i]);
            Require(item != null && item.itemType == ItemType.Equipment && (int)item.equipmentSlot == i, "장비 에셋이 없거나 장착 위치가 변경되었습니다.");
        }
        Require(data.foodBuffs != null && data.foodBuffs.Count <= 1000, "음식 효과 정보가 올바르지 않습니다.");
        foreach (SavedFoodBuff buff in data.foodBuffs)
            Require(buff != null && itemCatalog.Resolve(buff.itemId) != null && Finite(buff.remaining) && buff.remaining > 0, "음식 효과를 찾을 수 없습니다.");
        Require(RecipeBookManager.IsValidSaveJson(data.recipeBook), "레시피 정보가 올바르지 않습니다.");
        Require(data.minute >= 0 && data.minute < 60 && data.hour >= 0 && data.hour < 24 && data.day >= 1 && data.day <= 10 &&
            data.month >= 1 && data.month <= 3 && data.season >= 0 && data.season < 4 && data.year >= 1, "날짜 정보가 올바르지 않습니다.");
        Require(new SleepFatigue(data.sleepFatigueMinutes, data.sleepFatiguePercent).IsValid, "수면 피로 정보가 올바르지 않습니다.");
        Require(data.minutesAwake >= 0 && data.minutesAwake <= 2880, "깨어 있던 시간이 올바르지 않습니다.");
        Require(data.ratingHistory != null && data.ratingHistory.Length <= 1000, "가게 평점 정보가 올바르지 않습니다.");
        Require(Finite(data.earlyClosePenalty) && data.earlyClosePenalty >= 0f && data.earlyClosePenalty <= 10f,
            "조기 마감 평점 정보가 올바르지 않습니다.");
        Require(data.menuService?.IsScheduleValid != false, "가게 영업 시간이 올바르지 않습니다.");
        foreach (DishGrade grade in data.ratingHistory) Require((int)grade >= 1 && (int)grade <= 5, "평점 등급이 올바르지 않습니다.");
        var report = data.dailyReport;
        Require(report != null && report.revenue >= 0 && report.servedCount >= 0 && report.leftCount >= 0 && report.turnedAwayCount >= 0 && report.gradeSum >= 0 && Finite(report.ratingAtDayStart), "정산 정보가 올바르지 않습니다.");
        Require(report.shiftDay == 0 || (report.shiftDay >= 1 && report.shiftDay <= 10 &&
            report.shiftMonth >= 1 && report.shiftMonth <= 3 && (int)report.shiftSeason >= 0 &&
            (int)report.shiftSeason < 4 && report.shiftYear >= 1), "정산 날짜가 올바르지 않습니다.");
        ValidateGuests(data);
        Require(StoreRankSaveData.IsValid(report.rankProgress), "가게 랭크 정보가 올바르지 않습니다.");
        Require(StoreStaffSaveData.IsValid(data.staff) && report.staffServed >= 0 &&
            report.shiftStaff >= 0 && report.shiftStaff <= (data.staff?.employees ?? 0) &&
            (!report.dayInProgress || report.shiftStaff == 0 || data.staff?.unpaidWages == 0), "직원 고용 정보가 올바르지 않습니다.");
        Require(StoreTraffic.IsValid(report.periods), "시간대별 영업 정보가 올바르지 않습니다.");
        if (report.history != null)
        {
            foreach (var record in report.history)
                Require(record.day >= 1 && record.day <= 10 && record.month >= 1 && record.month <= 3 &&
                    (int)record.season >= 0 && (int)record.season < 4 && record.year >= 1 &&
                    record.revenue >= 0 && record.servedCount >= 0 && record.leftCount >= 0 && record.turnedAwayCount >= 0 &&
                    record.staffServed >= 0 && record.staffWagesPaid >= 0 && record.staffWagesUnpaid >= 0 &&
                    (long)record.staffWagesPaid + record.staffWagesUnpaid <= StoreStaff.MaximumEmployees * StoreStaff.DailyWage &&
                    Finite(record.averageGrade) && Finite(record.ratingBefore) && Finite(record.ratingAfter) && StoreTraffic.IsValid(record.periods) && StoreRankRecap.IsValid(record.rankRecap),
                    "정산 기록이 올바르지 않습니다.");
        }
        Require(StoreExpansionManager.Instance.CanRestoreTablePlacements(data.tablePlacements), "테이블 배치 정보가 올바르지 않습니다.");
        Require(StoreExpansionManager.CanRestoreTableStyles(data.tableStyles, data.tables), "가구 외형 정보가 올바르지 않습니다.");
        Require(StoreExpansionManager.Instance.CanRestoreStoreDesign(data.storeTileEdits, data.cookingToolPlacements),
            "가게 내부 편집 정보가 올바르지 않습니다.");
        Require(StoreExpansionManager.Instance.CanRestoreRelocations(data.storeRelocations, data.tables, data.tools,
            data.skippedExpansionTiles), "가구 재배치 정보가 올바르지 않습니다.");
        if (data.trayItem?.hasItem == true)
        {
            ValidateItem(data.trayItem);
            Require(data.trayItem.count == 1 && itemCatalog.Resolve(data.trayItem.id).itemType == ItemType.Dish,
                "쟁반의 요리 정보가 올바르지 않습니다.");
        }
        if (data.servingCounterItem != null && data.servingCounterItem.hasItem)
        {
            ValidateItem(data.servingCounterItem);
            Require(data.servingCounterItem.count == 1 && itemCatalog.Resolve(data.servingCounterItem.id).itemType == ItemType.Dish,
                "서빙대의 요리 정보가 올바르지 않습니다.");
        }
        Require(data.tableItems != null && data.tableItems.Count <= 1000 && data.removedPickups != null && data.removedPickups.Count <= 10000 && data.drops != null && data.drops.Count <= 10000, "월드 아이템 정보가 올바르지 않습니다.");
        foreach (SavedTable table in data.tableItems)
        { Require(table != null && !string.IsNullOrEmpty(table.path), "테이블 경로가 없습니다."); if (table.item != null && table.item.hasItem) ValidateItem(table.item); }
        foreach (SavedDrop drop in data.drops)
        { Require(drop != null && Finite(drop.position.x) && Finite(drop.position.y) && Finite(drop.position.z), "바닥 아이템 위치가 올바르지 않습니다."); ValidateItem(drop.item); }
    }

    private void ValidateItem(SavedItem entry)
    {
        Require(entry != null && entry.hasItem && entry.count > 0 && (int)entry.grade >= 0 && (int)entry.grade <= 5 &&
            itemCatalog.Resolve(entry.id) != null, "아이템 에셋을 찾을 수 없거나 수량/등급이 올바르지 않습니다.");
    }

    private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }

    private static string ObjectPath(Transform target, Transform relativeTo = null)
    {
        var parts = new List<string>();
        while (target != null && target != relativeTo)
        { parts.Add(target.name + "#" + target.GetSiblingIndex()); target = target.parent; }
        parts.Reverse();
        return string.Join("/", parts);
    }

    private void OnDestroy()
    {
        if (Instance != this) return;
        Instance = null;
        Time.timeScale = previousTimeScale;
    }

    [ContextMenu("Save/Save Game (Play Mode)")]
    private void SaveFromInspector() { if (Application.isPlaying) SaveGame(); }
    [ContextMenu("Save/Load Game (Play Mode)")]
    private void LoadFromInspector() { if (Application.isPlaying) menu?.ConfirmLoad(); }
}
