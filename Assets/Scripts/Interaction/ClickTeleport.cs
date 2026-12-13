using System;
using TMPro;
using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class CLickTeleport : MonoBehaviour, IInteractable
{
    [SerializeField] private Transform player;
    [SerializeField] private Transform targetPoint;
    [SerializeField] private Vector2 offset;
    [SerializeField] private EncyclopediaLocation arrivalLocation;
    [SerializeField] private string requiredLocationId;
    [SerializeField] private string lockedPrompt;
    [SerializeField] private string promptDestinationName;
    private DiscoveryJournal discoveryJournal;
    private static CLickTeleport storeEntrance;

    internal static event Action<Vector2, Vector2> Transitioned;
    internal static Vector2? StoreArrival => storeEntrance != null && storeEntrance.targetPoint != null
        ? (Vector2)storeEntrance.targetPoint.position + storeEntrance.offset : null;

    internal static bool TryGetStoreExterior(out PolygonCollider2D wall, out Vector3 doorPosition)
    {
        wall = storeEntrance != null ? storeEntrance.GetComponentInParent<PolygonCollider2D>() : null;
        doorPosition = wall != null ? storeEntrance.transform.position : default;
        return wall != null && wall.isActiveAndEnabled;
    }

    private void Awake()
    {
        if (CompareTag("Door")) storeEntrance = this;
    }

    private void Start()
    {
        ShowPrompt(transform, targetPoint, "좌클릭", promptDestinationName);
        if (string.IsNullOrEmpty(requiredLocationId)) return;
        discoveryJournal = GameSaveManager.Instance?.Discoveries;
        if (TavernUiTheme.SuppressWorldGuideLabels) return;
        if (discoveryJournal != null) discoveryJournal.LocationsChanged += RefreshRequirementLabel;
        RefreshRequirementLabel();
    }

    private bool HasTravelAccess() => string.IsNullOrEmpty(requiredLocationId) ||
        discoveryJournal?.HasVisitedLocation(requiredLocationId) == true;

    private void RefreshRequirementLabel()
    {
        var label = GetComponentInChildren<TextMeshPro>(true);
        if (label != null) label.text = HasTravelAccess() ? "심층 분기방 · 좌클릭" : "심층 분기방 · 잠김";
    }

    private void OnDestroy()
    {
        if (storeEntrance == this) storeEntrance = null;
        if (discoveryJournal != null) discoveryJournal.LocationsChanged -= RefreshRequirementLabel;
    }

    public void Interact()
    {
        var traveler = player != null ? player : Manager.Instance?.player?.transform;
        if (traveler == null || targetPoint == null || !CanTravel()) return;
        float distance = Manager.Instance != null ? Manager.Instance.interactDistance : 2f;
        if (Vector2.Distance(transform.position, traveler.position) > distance) return;
        if (!HasTravelAccess())
        {
            GameSaveManager.Instance?.SetNotice(lockedPrompt);
            return;
        }
        MoveTraveler(traveler, (Vector2)targetPoint.position + offset);
        if (arrivalLocation != null) GameSaveManager.Instance?.Discoveries.DiscoverLocation(arrivalLocation.Id);
    }

    internal static bool CanTravel(bool allowKnifePull = false)
    {
        var manager = Manager.Instance;
        return manager == null || (manager.CanAct && (allowKnifePull || !manager.isKnifeStuck) &&
            !GameSaveManager.BlocksGameplayInput);
    }

    internal static void MoveTraveler(Transform player, Vector2 destination)
    {
        Sfx.Play(SfxId.Door);
        var body = player.GetComponent<Rigidbody2D>();
        Vector2 previous = body != null ? body.position : (Vector2)player.position;
        if (body != null)
        {
            body.linearVelocity = Vector2.zero;
            body.angularVelocity = 0f;
            body.position = destination;
        }
        player.position = new Vector3(destination.x, destination.y, player.position.z);

        var camera = Camera.main;
        if (camera != null && camera.TryGetComponent<CameraFollow>(out var follow))
            follow.SnapToTraveler(player, destination);
        Transitioned?.Invoke(previous, destination);
    }

    internal static void ShowPrompt(Transform portal, Transform destination, string input, string customName = null)
    {
        if (destination == null || !TavernUiTheme.Active || TavernUiTheme.SuppressWorldGuideLabels) return;
        string place = !string.IsNullOrWhiteSpace(customName) ? customName : destination.name switch
        {
            "Door_In" => "주점",
            "Door_Out" or "VillageReturn" or "CaveEnter" => "마을",
            "StageExit" => "보스 전투",
            "StageEnter" or "GoblinCaveArrival" => "고블린 동굴",
            "CaveArrival" => "좀비 동굴",
            "NightcapCaveArrival" => "밤빛 버섯동굴",
            _ => null
        };
        if (place == null) return;

        var label = portal.GetComponentInChildren<TextMeshPro>(true);
        if (label == null)
        {
            var sample = FindAnyObjectByType<TextMeshPro>();
            if (sample == null) return;

            var hint = new GameObject("PortalLabel", typeof(RectTransform), typeof(TextMeshPro));
            hint.transform.SetParent(portal, false);
            hint.transform.localPosition = new Vector3(0, 1.35f, -0.1f);
            label = hint.GetComponent<TextMeshPro>();
            label.font = sample.font;
            label.rectTransform.sizeDelta = new Vector2(5f, 0.8f);
            label.fontSize = 3f;
            label.alignment = TextAlignmentOptions.Center;
            label.color = new Color32(255, 235, 197, 255);
            label.GetComponent<MeshRenderer>().sortingOrder = 110;
        }
        label.text = $"{place} · {input}";
    }

    private void Reset() => GetComponent<Collider2D>().isTrigger = true;
}
