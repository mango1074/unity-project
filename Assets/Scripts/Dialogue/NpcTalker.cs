using UnityEngine;

[RequireComponent(typeof(Collider2D))]
[DisallowMultipleComponent]
public sealed class NpcTalker : MonoBehaviour, IInteractable
{
    [SerializeField] private NpcConversation conversation;
    [SerializeField] private StoreManagementUI managementUI;
    [SerializeField] private Font dialogueFont;
    [SerializeField] private CookingToolUpgradeUI upgradeUI;
    [SerializeField] private Sprite talkMarker;
    private SpriteRenderer marker;
    private Vector3 markerRest;

    public NpcConversation Conversation => conversation;
    public StoreManagementUI ManagementUI => managementUI != null ? managementUI : FindAnyObjectByType<StoreManagementUI>();
    public Font DialogueFont => dialogueFont;
    public CookingToolUpgradeUI UpgradeUI => upgradeUI != null ? upgradeUI : FindAnyObjectByType<CookingToolUpgradeUI>();

    private void Awake()
    {
        if (talkMarker == null) return;
        var obj = new GameObject("TalkMarker", typeof(SpriteRenderer));
        obj.transform.SetParent(transform, false);
        markerRest = new Vector3(0f, 1.1f, 0f);
        obj.transform.localPosition = markerRest;
        marker = obj.GetComponent<SpriteRenderer>();
        marker.sprite = talkMarker;
        var body = GetComponent<SpriteRenderer>();
        if (body != null)
        {
            marker.sortingLayerID = body.sortingLayerID;
            marker.sortingOrder = body.sortingOrder + 10;
        }
    }

    private void Update()
    {
        if (marker == null) return;
        marker.enabled = Time.timeScale > 0f && Manager.Instance != null && Manager.Instance.CanAct && IsPlayerCloseEnough();
        if (marker.enabled) marker.transform.localPosition = markerRest + Vector3.up * (Mathf.Sin(Time.time * 3f) * 0.04f);
    }

    public bool IsPlayerCloseEnough()
    {
        var manager = Manager.Instance;
        if (manager == null || manager.player == null) return false;
        Vector2 player = manager.player.transform.position;
        Vector2 closest = GetComponent<Collider2D>().ClosestPoint(player);
        return Vector2.Distance(player, closest) <= manager.interactDistance;
    }

    public void Interact()
    {
        if (!isActiveAndEnabled || Manager.Instance == null || !Manager.Instance.CanAct ||
            GameSaveManager.BlocksGameplayInput || Time.timeScale <= 0f || !IsPlayerCloseEnough()) return;
        NpcDialogueUI.GetOrCreate().Begin(this);
    }

    private void OnDisable()
    {
        if (NpcDialogueUI.Instance != null) NpcDialogueUI.Instance.CloseIfSource(this);
    }

    private void Reset()
    {
        GetComponent<Collider2D>().isTrigger = true;
        int layer = LayerMask.NameToLayer("Interactable");
        if (layer >= 0) gameObject.layer = layer;
    }
}
