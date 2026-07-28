using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class ClickInteractor : MonoBehaviour
{
    [SerializeField] private Camera targetCamera;
    [SerializeField] private LayerMask interactableLayer;

    private void Awake()
    {
        if (targetCamera == null)
        {
            targetCamera = Camera.main;
        }
    }

    private void Update()
    {
        if (Mouse.current == null || targetCamera == null)
        {
            return;
        }

        if (!Mouse.current.leftButton.wasPressedThisFrame)
        {
            return;
        }

        Vector2 mouseScreenPosition = Mouse.current.position.ReadValue();
        Vector3 mouseWorldPosition = targetCamera.ScreenToWorldPoint(mouseScreenPosition);
        Collider2D hit = Physics2D.OverlapPoint(mouseWorldPosition, interactableLayer);

        if (hit == null)
        {
            Manager.Instance.player.GetComponentInChildren<PlayerAttack>().AttackStart();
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
}
