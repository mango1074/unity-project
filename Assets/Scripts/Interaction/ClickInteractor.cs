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
            GetSecondaryInteractableUnderPointer()?.SecondaryInteract();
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

    internal static bool IsPointingAt(Component target)
    {
        if (Instance == null || EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            return false;
        var hit = Instance.GetColliderUnderPointer();
        return hit != null && ReferenceEquals(target, hit.GetComponentInParent<IInteractable>());
    }

    public static bool IsPointerOverInteractable()
    {
        return Instance != null && Instance.GetColliderUnderPointer() != null;
    }

    // 줍기 전용 음식/아이템은 우클릭 조준을 막지 않는다. 테이블 등 실제 우클릭 기능만 우선한다.
    public static bool IsPointerOverSecondaryInteractable()
    {
        return Instance != null && Instance.GetSecondaryInteractableUnderPointer() != null;
    }

    private ISecondaryInteractable GetSecondaryInteractableUnderPointer()
    {
        if (Mouse.current == null || targetCamera == null) return null;
        Vector2 position = targetCamera.ScreenToWorldPoint(Mouse.current.position.ReadValue());
        foreach (Collider2D hit in Physics2D.OverlapPointAll(position, interactableLayer))
        {
            var secondary = hit.GetComponent<ISecondaryInteractable>() ?? hit.GetComponentInParent<ISecondaryInteractable>();
            if (secondary != null) return secondary;
        }
        return null;
    }

    private Collider2D GetColliderUnderPointer()
    {
        if (Mouse.current == null || targetCamera == null)
        {
            return null;
        }

        Vector2 mouseScreenPosition = Mouse.current.position.ReadValue();
        Vector3 mouseWorldPosition = targetCamera.ScreenToWorldPoint(mouseScreenPosition);
        return GetInteractableAtPoint(mouseWorldPosition);
    }

    private Collider2D GetInteractableAtPoint(Vector2 worldPosition)
    {
        foreach (var hit in Physics2D.OverlapPointAll(worldPosition, interactableLayer))
        {
            // 자동 획득 아이템은 공격과 그 뒤의 다른 상호작용을 가로채지 않는다.
            if (hit.GetComponentInParent<ItemPickup>() != null) continue;
            if (hit.GetComponentInParent<IInteractable>() != null) return hit;
        }
        return null;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }
}


