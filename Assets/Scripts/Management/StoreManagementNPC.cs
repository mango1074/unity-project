using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class StoreManagementNPC : MonoBehaviour, IInteractable
{
    [SerializeField] private StoreManagementUI managementUI;

    public void Interact()
    {
        var talker = GetComponent<NpcTalker>();
        if (talker != null && talker.Conversation != null && talker.Conversation.presentation == NpcDialoguePresentation.Counter)
        {
            talker.Interact();
            return;
        }
        if (managementUI == null)
        {
            managementUI = FindAnyObjectByType<StoreManagementUI>();
        }

        managementUI?.Toggle();
    }

    private void Reset()
    {
        Collider2D npcCollider = GetComponent<Collider2D>();
        npcCollider.isTrigger = true;

        int interactableLayer = LayerMask.NameToLayer("Interactable");

        if (interactableLayer >= 0)
        {
            gameObject.layer = interactableLayer;
        }
    }
}
