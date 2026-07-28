using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class CustomerSpawner : MonoBehaviour
{
    [Header("Customer")]
    [SerializeField] private CustomerNPC customerPrefab;
    [SerializeField] private Transform spawnPoint;
    [SerializeField] private Transform customerParent;
    [Min(0.1f)]
    [SerializeField] private float spawnInterval = 3f;

    [Header("Scene References")]
    [SerializeField] private TableSlot[] tableSlots;
    [SerializeField] private PlayerInventory playerInventory;
    [SerializeField] private Transform queuePoint;
    [SerializeField] private Transform exitPoint;

    private Coroutine spawnRoutine;

    public bool IsSpawning => spawnRoutine != null;

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.pKey.wasPressedThisFrame)
        {
            ToggleSpawning();
        }
    }

    public void ToggleSpawning()
    {
        if (IsSpawning)
        {
            StopSpawning();
            return;
        }

        StartSpawning();
    }

    public void StartSpawning()
    {
        if (IsSpawning || customerPrefab == null || spawnPoint == null)
        {
            return;
        }

        spawnRoutine = StartCoroutine(SpawnRoutine());
    }

    public void StopSpawning()
    {
        if (!IsSpawning)
        {
            return;
        }

        StopCoroutine(spawnRoutine);
        spawnRoutine = null;
    }

    private IEnumerator SpawnRoutine()
    {
        while (true)
        {
            SpawnCustomer();
            yield return new WaitForSeconds(spawnInterval);
        }
    }

    private void SpawnCustomer()
    {
        CustomerNPC customer = Instantiate(
            customerPrefab,
            spawnPoint.position,
            Quaternion.identity,
            customerParent
        );

        customer.Initialize(tableSlots, playerInventory, queuePoint, exitPoint);
    }

    private void OnDisable()
    {
        StopSpawning();
    }
}
