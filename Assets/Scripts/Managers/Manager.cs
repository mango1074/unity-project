using UnityEngine;
public class Manager : MonoBehaviour
{
    public static Manager Instance { get; private set; }

    [Header("# Attack Info")]
    public int knifeNum = 1;
    public bool isKnifeStuck = false;
    public bool isAttacking = false;
    [Header("# Interact Info")]
    public bool isInteracting = false;
    public float interactDistance = 2f;
    [Header("# Stove Info")]
    public float temperature = 0f;
    public int stoveLevel = 1;
    [Header("# Game Object")]
    public GameObject player;
    public PoolManager pool;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }
}
