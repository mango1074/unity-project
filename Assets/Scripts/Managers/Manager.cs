using UnityEngine;
public class Manager : MonoBehaviour
{
    public static Manager Instance { get; private set; }

    [Header("# Interact Info")]
    public bool Interacting = false;
    public float interactDistance = 2f;
    [Header("# Stove Info")]
    public float temperature = 0f;
    public int stoveLevel = 1;
    [Header("# Game Object")]
    public PlayerController player;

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
