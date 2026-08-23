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
    [SerializeField] private MoneyManager moneyManager;
    [SerializeField] private Transform queuePoint;
    [SerializeField] private Transform exitPoint;
    [SerializeField] private Vector2 queueDirection = Vector2.right;
    [Min(0.5f)]
    [SerializeField] private float queueSpacing = 1.25f;

    private Coroutine spawnRoutine;

    public bool IsSpawning => spawnRoutine != null;

    private void Awake()
    {
        if (moneyManager == null)
        {
            moneyManager = FindAnyObjectByType<MoneyManager>();
        }
    }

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

        customer.Initialize(moneyManager, queuePoint, exitPoint, queueDirection, queueSpacing);
    }

    private void OnDisable()
    {
        StopSpawning();
    }
}
