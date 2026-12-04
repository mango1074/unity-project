using UnityEngine;

[DisallowMultipleComponent]
internal sealed class PersonalRoomStorage : MonoBehaviour
{
    [SerializeField] private StoreExpansionManager expansion;
    [SerializeField] private StorageChest[] stageChests;
    [SerializeField] private StorageChest[] testChests;

    private bool visibilityPending;

    private void Start()
    {
        if (expansion == null) return;

        expansion.StateChanged += QueueVisibility;
        foreach (var chest in stageChests) chest.Changed += QueueVisibility;
        foreach (var chest in testChests) chest.Changed += QueueVisibility;
        RefreshVisibility();
    }

    private void OnDestroy()
    {
        if (expansion != null) expansion.StateChanged -= QueueVisibility;
        foreach (var chest in stageChests) if (chest != null) chest.Changed -= QueueVisibility;
        foreach (var chest in testChests) if (chest != null) chest.Changed -= QueueVisibility;
    }

    private void QueueVisibility() => visibilityPending = true;

    private void LateUpdate()
    {
        if (visibilityPending) RefreshVisibility();
    }

    private void RefreshVisibility()
    {
        visibilityPending = false;
        int unlocked = Mathf.Max(1, expansion.CurrentStage) + 1;
        bool testEnabled = GameplayTestSettings.AllowsTestGrants;
        for (int i = 0; i < stageChests.Length; i++)
            SetChestVisible(stageChests[i], testEnabled || i < unlocked);
        foreach (var chest in testChests)
            SetChestVisible(chest, testEnabled);
    }

    private static void SetChestVisible(StorageChest chest, bool unlocked)
    {
        // Let older saves recover stored items before hiding a chest from the room.
        bool visible = unlocked || chest.Items.Count > 0;
        if (chest.gameObject.activeSelf != visible) chest.gameObject.SetActive(visible);
    }
}
