using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class ClickInteractor : MonoBehaviour
{
    public static ClickInteractor Instance { get; private set; }

    [SerializeField] private Camera targetCamera;
    [SerializeField] private LayerMask interactableLayer;

    private void Awake()
    {
        Instance = this;

        if (targetCamera == null)
        {
            targetCamera = Camera.main;
        }
    }

    private void Update()
    {
        if (NpcDialogueUI.BlocksWorldInput || NpcServicePause.BlocksWorldInput || StorageChestUI.BlocksWorldInput ||
            StoreExpansionManager.Instance?.PlacementMode?.IsOpen == true) return;
        if (Mouse.current == null || targetCamera == null)
        {
            return;
        }

        bool leftClicked = Mouse.current.leftButton.wasPressedThisFrame;
        bool rightClicked = Mouse.current.rightButton.wasPressedThisFrame;

        if (!leftClicked && !rightClicked)
        {
            return;
        }

        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
        {
            return;
        }

        Collider2D hit = GetColliderUnderPointer();

        if (Manager.Instance != null && Manager.Instance.Vitality != null && Manager.Instance.Vitality.IsDead)
            return;

        if (hit == null)
        {
            if (leftClicked)
            {
                Manager.Instance.player.GetComponentInChildren<PlayerAttack>().AttackStart();
            }

            return;
        }

        if (rightClicked)
        {
            ISecondaryInteractable secondaryInteractable =
                hit.GetComponent<ISecondaryInteractable>() ??
                hit.GetComponentInParent<ISecondaryInteractable>();

            secondaryInteractable?.SecondaryInteract();
            return;
        }

        IInteractable interactable = hit.GetComponent<IInteractable>();

        if (interactable == null)
        {
            interactable = hit.GetComponentInParent<IInteractable>();
        }

        if (interactable != null)
        {
            interactable.Interact();
        }
    }

    public static bool IsPointerOverInteractable()
    {
        return Instance != null && Instance.GetColliderUnderPointer() != null;
    }

    private Collider2D GetColliderUnderPointer()
    {
        if (Mouse.current == null || targetCamera == null)
        {
            return null;
        }

        Vector2 mouseScreenPosition = Mouse.current.position.ReadValue();
        Vector3 mouseWorldPosition = targetCamera.ScreenToWorldPoint(mouseScreenPosition);
        return Physics2D.OverlapPoint(mouseWorldPosition, interactableLayer);
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }
}


