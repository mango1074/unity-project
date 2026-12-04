using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider2D))]
public sealed class BossDepthPassage : MonoBehaviour, IInteractable
{
    [SerializeField] private Boss2Encounter encounter;
    [Tooltip("비워두면 보스 전투 영역의 중앙에 나타납니다. 보스의 자식이 아닌 고정 지점을 지정하세요.")]
    [SerializeField] private Transform appearancePoint;
    [SerializeField] private Transform destination;
    [SerializeField] private GameObject indicator;

    private BoxCollider2D selection;
    private Vector3 roomAnchor;

    private void Awake()
    {
        selection = GetComponent<BoxCollider2D>();
        roomAnchor = appearancePoint != null ? appearancePoint.position
            : encounter != null ? encounter.RoomCenter : transform.position;
        transform.position = roomAnchor;
        SetVisible(false);
    }

    private void LateUpdate()
    {
        // 보스 이동/돌진/착지 위치와 무관한 고정 월드 좌표를 사용합니다.
        transform.position = roomAnchor;
        SetVisible(encounter != null && encounter.State == Boss2Encounter.EncounterState.Completed);
    }

    public void Interact()
    {
        var manager = Manager.Instance;
        if (!isActiveAndEnabled || encounter == null || encounter.State != Boss2Encounter.EncounterState.Completed
            || selection == null || !selection.enabled || destination == null
            || manager == null || manager.player == null || !CLickTeleport.CanTravel())
            return;

        var player = manager.player.transform;
        if (Vector2.Distance(player.position, selection.ClosestPoint(player.position)) > manager.interactDistance)
            return;

        encounter.ResetForDeparture();
        SetVisible(false);
        CLickTeleport.MoveTraveler(player, destination.position);
        GameSaveManager.Instance?.Discoveries.DiscoverLocation(DiscoveryJournal.DepthCrossroads);
    }

    private void SetVisible(bool visible)
    {
        if (selection != null) selection.enabled = visible;
        if (indicator != null && indicator.activeSelf != visible)
            indicator.SetActive(visible);
    }

    private void OnDisable() => SetVisible(false);
}
