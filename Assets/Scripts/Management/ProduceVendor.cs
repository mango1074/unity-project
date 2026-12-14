using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[RequireComponent(typeof(Collider2D))]
public sealed class ProduceVendor : MonoBehaviour, IInteractable
{
    [SerializeField] private Item[] goods;
    private readonly NpcServicePause pause = new NpcServicePause();
    private GameObject window;
    private Text status;
    private InventoryManager inventory;
    private static int Price(Item item) => item.itemId switch
    {
        1104 => 90, 1013 => 120, 1000 => 65, 1010 => 70, 1008 => 90,
        1007 => 75, 1009 => 160, 1019 => 100, 1102 => 130, _ => 0
    };

    public void Interact()
    {
        var manager = Manager.Instance;
        if (manager == null || !manager.CanAct || manager.player == null ||
            MoneyManager.Instance == null || (window != null && window.activeSelf)) return;
        Vector2 pos = manager.player.transform.position;
        if (Vector2.Distance(pos, GetComponent<Collider2D>().ClosestPoint(pos)) > manager.interactDistance)
        {
            GameSaveManager.Instance?.SetNotice("식료품 상인에게 조금 더 가까이 가세요.");
            return;
        }
        inventory = FindAnyObjectByType<InventoryManager>();
        if (inventory == null || goods == null) return;
        if (window == null) Build();
        if (!pause.TryAcquire()) return;
        window.SetActive(true);
        ShowBalance("오늘의 식재료");
    }

    private void Buy(Item item)
    {
        int price = Price(item);
        var wallet = MoneyManager.Instance;
        if (price <= 0 || inventory == null || wallet == null || !window.activeSelf) return;
        if (!wallet.TrySpendMoney(price))
        {
            ShowBalance(FirstDayTutorial.BuyingBasics ? "화로와 도마를 먼저 구매하세요." : "소지금이 부족해요.");
            return;
        }
        if (!inventory.TryAddItem(item))
        {
            wallet.AddMoney(price);
            ShowBalance("가방을 비워 주세요.");
            return;
        }
        ShowBalance(item.itemName + " 1개 구입");
    }

    private void ShowBalance(string message) =>
        status.text = $"{message}    ·    소지금 {MoneyManager.Instance.CurrentMoney:N0}원";

    private void Build()
    {
        var font = GameFonts.Resolve(null);
        window = new GameObject("ProduceMarket", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        window.SetActive(false);
        window.transform.SetParent(transform, false);
        var canvas = window.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        TavernUiTheme.ConfigureCanvas(window.GetComponent<CanvasScaler>());
        var backdrop = StoreEditorControls.Rect(window.transform, "Shade", 0, 0, 0, 0);
        backdrop.anchorMin = Vector2.zero;
        backdrop.anchorMax = Vector2.one;
        TavernUiTheme.SkinJournalBackdrop(backdrop.gameObject.AddComponent<Image>());
        var frame = StoreEditorControls.Rect(backdrop, "Market", 0, 0, 728, 438);
        frame.anchorMin = frame.anchorMax = frame.pivot = Vector2.one * .5f;
        TavernUiTheme.SkinDark(frame.gameObject.AddComponent<Image>());
        StoreEditorControls.Label(frame, "Title", "마을 식료품점", font, 30, 11, 500, 46, 26, TavernUiTheme.Cream);
        StoreEditorControls.Button(frame, "Close", "닫기", font, 598, 15, 108, 38, Close);
        var paper = StoreEditorControls.Rect(frame, "Stock", 14, 66, 700, 307);
        TavernUiTheme.SkinLedgerPaper(paper.gameObject.AddComponent<Image>());
        for (int i = 0; i < goods.Length; i++)
        {
            var item = goods[i];
            if (item == null || Price(item) <= 0) continue;
            var button = StoreEditorControls.Button(paper, "Buy" + item.itemId, "",
                font, 17 + i % 3 * 225, 18 + i / 3 * 92, 214, 84, () => Buy(item));
            var icon = StoreEditorControls.Rect(button.transform, "Icon", 15, 18, 48, 48).gameObject.AddComponent<Image>();
            icon.sprite = item.icon;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            StoreEditorControls.Label(button.transform, "Product", $"{item.itemName}\n{Price(item):N0}원", font,
                76, 9, 126, 66, 18, TavernUiTheme.Ink);
        }
        status = StoreEditorControls.Label(frame, "Status", "", font, 26, 380, 670, 42, 18, TavernUiTheme.Cream);
    }

    private void Update()
    {
        if (window == null || !window.activeSelf) return;
        if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) Close();
        else pause.Maintain();
    }

    private void Close()
    {
        if (window != null) window.SetActive(false);
        pause.Release();
    }

    private void OnDisable() => Close();
}
