using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class CookingToolUpgradeNPC : MonoBehaviour, IInteractable
{
    [SerializeField] private CookingToolUpgradeUI upgradeUI;

    public void Interact()
    {
        var talker = GetComponent<NpcTalker>();
        if (talker != null && talker.Conversation != null && talker.Conversation.presentation == NpcDialoguePresentation.Counter)
        {
            talker.Interact();
            return;
        }
        if (upgradeUI == null) upgradeUI = FindAnyObjectByType<CookingToolUpgradeUI>();
        upgradeUI?.Toggle();
    }

    private void Reset()
    {
        GetComponent<Collider2D>().isTrigger = true;
        int layer = LayerMask.NameToLayer("Interactable");
        if (layer >= 0) gameObject.layer = layer;
    }
}
