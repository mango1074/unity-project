using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider2D))]
public sealed class BossDepthPassage : MonoBehaviour, IInteractable
{
    [SerializeField] private Boss2Encounter encounter;
    [SerializeField] private Collider2D bossBody;
    [SerializeField] private Transform destination;
    [SerializeField] private GameObject indicator;

    private BoxCollider2D selection;
    private Vector3 roomAnchor;

    private void Awake()
    {
        selection = GetComponent<BoxCollider2D>();
        roomAnchor = transform.position;
        SetVisible(false);
    }

    private void LateUpdate()
    {
        if (encounter == null)
            return;

        if (encounter.State == Boss2Encounter.EncounterState.Completed)
        {
            transform.position = roomAnchor;
            SetVisible(true);
            return;
        }

        bool visible = encounter.State == Boss2Encounter.EncounterState.Fighting
            && bossBody != null && bossBody.isActiveAndEnabled;
        if (visible)
            transform.position = bossBody.bounds.center;
        SetVisible(visible);
    }

    public void Interact()
    {
        var manager = Manager.Instance;
        if (selection == null || !selection.enabled || destination == null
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
        selection.enabled = visible;
        if (indicator != null && indicator.activeSelf != visible)
            indicator.SetActive(visible);
    }
}
