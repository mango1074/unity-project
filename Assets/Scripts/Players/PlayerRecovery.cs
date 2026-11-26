using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerHealth))]
public sealed class PlayerRecovery : MonoBehaviour
{
    [SerializeField] private Transform returnPoint;
    private PlayerHealth health;

    private void Awake()
    {
        health = GetComponent<PlayerHealth>();
        health.Died += BeginRecovery;
    }

    private void OnDestroy()
    {
        if (health != null) health.Died -= BeginRecovery;
    }

    private void BeginRecovery()
    {
        if (returnPoint != null) StartCoroutine(ReturnToTown());
    }

    private IEnumerator ReturnToTown()
    {
        // Let the damage, attack and collision callbacks finish before moving the rigidbody.
        yield return null;
        if (!health.IsDead || returnPoint == null) yield break;
        if (StorageChestUI.Instance?.IsOpen == true) StorageChestUI.Instance.Close();
        if (NpcDialogueUI.Instance?.IsOpen == true) NpcDialogueUI.Instance.Close();
        FindAnyObjectByType<Boss2Encounter>()?.ResetForDeparture();
        CLickTeleport.MoveTraveler(transform, returnPoint.position);
        health.Revive();
        GameSaveManager.Instance?.SetNotice("집 앞으로 돌아왔어요. 체력이 회복됐습니다.");
    }
}
