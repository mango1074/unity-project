using UnityEngine;

public class Manager : MonoBehaviour
{
    public static Manager Instance { get; private set; }
    
    public float temperature = 0f;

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
