using UnityEngine;

public class DamagePopupSpawner : MonoBehaviour
{
    public static DamagePopupSpawner Instance { get; private set; }

    [SerializeField] private GameObject damagePopupPrefab;
    [SerializeField] private Vector3 spawnOffset = new Vector3(0f, 0.5f, 0f);
    [SerializeField] private float randomOffsetRange = 0.25f;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    public void Create(Vector3 position, float damage, bool isCrit = false)
    {
        Vector3 randomOffset = new Vector3(
            Random.Range(-randomOffsetRange, randomOffsetRange),
            Random.Range(-0.1f, 0.1f),
            0f
        );

        Vector3 spawnPos = position + spawnOffset + randomOffset;

        GameObject popupObj = Instantiate(damagePopupPrefab, spawnPos, Quaternion.identity);
        DamagePopup popup = popupObj.GetComponent<DamagePopup>();
        popup.Setup(damage, isCrit);
    }
}