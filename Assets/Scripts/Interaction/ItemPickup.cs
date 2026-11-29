using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class ItemPickup : MonoBehaviour, IInteractable
{
    [SerializeField] private InventoryManager inventoryManager;
    [SerializeField] private Item itemToGive;
    [SerializeField] private DishGrade dishGrade;
    [SerializeField] private int priceAdjustment;
    [SerializeField] private bool destroyAfterPickup = true;

    private bool hasBeenPickedUp;
    private Collider2D pickupCollider;
    private GameObject contactPlayer;
    private Collider2D[] playerBodies;
    private float nextCheck, nextNotice;
    private bool waitForPlayerExit;
    internal int Quantity { get; private set; } = 1;

    public Item ItemToGive => itemToGive;
    public DishGrade Grade => dishGrade;
    public int PriceAdjustment => priceAdjustment;
    public bool HasBeenPickedUp => hasBeenPickedUp;

    private void Awake()
    {
        pickupCollider = GetComponent<Collider2D>();
        pickupCollider.isTrigger = true;
    }

    private void Update()
    {
        if (Time.time < nextCheck || hasBeenPickedUp) return;
        nextCheck = Time.time + 0.1f;
        Interact();
    }

    // 직접 내려놓은 물건은 몸에서 한 번 떨어진 뒤에 다시 줍는다.
    internal void RequirePlayerExit() => waitForPlayerExit = true;

    public void Initialize(InventoryManager targetInventoryManager, Item item)
    {
        Initialize(targetInventoryManager, item, DishGrade.None);
    }

    public void Initialize(InventoryManager targetInventoryManager, Item item, DishGrade grade, int adjustment = 0)
    {
        Initialize(targetInventoryManager, item, grade, adjustment, 1);
    }

    internal void Initialize(InventoryManager targetInventoryManager, Item item, DishGrade grade, int adjustment, int quantity)
    {
        inventoryManager = targetInventoryManager;
        itemToGive = item;
        dishGrade = DishGradeUtility.NormalizeForItem(item, grade);
        priceAdjustment = adjustment;
        Quantity = Mathf.Clamp(quantity, 1, ItemStackTransfer.MaxStackCount);
        hasBeenPickedUp = false;
        waitForPlayerExit = false;
        nextCheck = Time.time + 0.25f;
    }

    public void Interact()
    {
        if (hasBeenPickedUp || itemToGive == null || Time.timeScale <= 0 ||
            GameSaveManager.BlocksGameplayInput || Manager.Instance == null ||
            Manager.Instance.isInteracting || Manager.Instance.Vitality?.IsDead == true)
        {
            return;
        }
        bool touching = IsTouchingPlayerBody();
        if (waitForPlayerExit)
        {
            if (!touching) waitForPlayerExit = false;
            return;
        }
        if (!touching) return;
        if (inventoryManager == null) inventoryManager = FindAnyObjectByType<InventoryManager>();
        if (inventoryManager == null) return;

        if (Quantity > 1)
        {
            var items = inventoryManager.items;
            var stack = ItemStackTransfer.FindStack(items, itemToGive, dishGrade, priceAdjustment);
            int count = Mathf.Min(Quantity, ItemStackTransfer.MaxStackCount - (stack?.count ?? 0));
            if (count <= 0 || !ItemStackTransfer.CanAdd(items, inventoryManager.MaxSlotCount, itemToGive, dishGrade, priceAdjustment, count, out _))
            {
                ShowCapacityNotice();
                return;
            }
            ItemStackTransfer.AddChecked(items, itemToGive, dishGrade, priceAdjustment, count);
            Quantity -= count;
            inventoryManager.NotifyItemsChanged();
            GameSaveManager.Instance?.Discoveries.Discover(itemToGive);
            if (Quantity > 0) return;
        }
        else if (!inventoryManager.TryAddItem(itemToGive, dishGrade, priceAdjustment))
        {
            ShowCapacityNotice();
            return;
        }

        Sfx.Play(SfxId.Pickup);
        hasBeenPickedUp = true;
        if (destroyAfterPickup)
        {
            Destroy(gameObject);
        }
    }

    private void ShowCapacityNotice()
    {
        if (Time.unscaledTime < nextNotice) return;
        nextNotice = Time.unscaledTime + 2f;
        var stack = ItemStackTransfer.FindStack(inventoryManager.items, itemToGive, dishGrade, priceAdjustment);
        string message = stack != null && stack.count >= ItemStackTransfer.MaxStackCount
            ? $"{itemToGive.itemName} 보관 한도({ItemStackTransfer.MaxStackCount}개)에 도달했어요. I를 눌러 아이템을 정리해 주세요."
            : "인벤토리 공간이 부족해요. I를 눌러 아이템을 정리한 뒤 다시 주워 주세요.";

        if (GameSaveManager.Instance != null)
            GameSaveManager.Instance.SetNotice(message);
        else
            Debug.Log(message, this);
    }

    private bool IsTouchingPlayerBody()
    {
        var player = Manager.Instance?.player;
        if (player == null || pickupCollider == null || !pickupCollider.enabled) return false;
        if (contactPlayer != player)
        {
            contactPlayer = player;
            playerBodies = player.GetComponentsInChildren<Collider2D>(true);
        }
        // 상호작용/공격 트리거가 아닌 실제 몸통 콜라이더만 사용한다.
        // 레이어 충돌 설정과 관계없이 접촉을 확인하므로 몬스터 통과 설정과 독립적이다.
        foreach (var body in playerBodies)
            if (body != null && body.enabled && body.gameObject.activeInHierarchy && !body.isTrigger &&
                body.bounds.Intersects(pickupCollider.bounds) && body.Distance(pickupCollider).isOverlapped)
                return true;
        return false;
    }

    private void Reset()
    {
        Collider2D pickupCollider = GetComponent<Collider2D>();
        pickupCollider.isTrigger = true;
    }
}
