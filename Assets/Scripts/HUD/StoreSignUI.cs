using UnityEngine;

public class StoreSignUI : MonoBehaviour
{
    [SerializeField] private GameObject openSignObject;
    [SerializeField] private GameObject closedSignObject;

    private void Start()
    {
        StoreManager.Instance.OnStoreOpenStateChanged += UpdateSign;
        UpdateSign(StoreManager.Instance.IsStoreOpen); 
    }

    private void OnDestroy()
    {
        if (StoreManager.Instance != null)
            StoreManager.Instance.OnStoreOpenStateChanged -= UpdateSign;
    }

    private void UpdateSign(bool isOpen)
    {
        openSignObject.SetActive(isOpen);
        closedSignObject.SetActive(!isOpen);
    }
}