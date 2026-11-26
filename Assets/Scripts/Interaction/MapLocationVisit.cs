using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider2D))]
public sealed class MapLocationVisit : MonoBehaviour
{
    private void OnTriggerEnter2D(Collider2D other)
    {
        var player = Manager.Instance?.player;
        if (other.isTrigger || player == null || other.attachedRigidbody?.gameObject != player) return;
        GameSaveManager.Instance?.Discoveries.DiscoverLocation(DiscoveryJournal.DepthCrossroads);
    }
}
