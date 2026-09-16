using System;
using UnityEngine;

public class StoreManager : MonoBehaviour
{
    public static StoreManager Instance { get; private set; }

    [Header("영업 시간 설정")]
    [SerializeField] private int openHour = 6;   //오픈시간
    [SerializeField] private int closeHour = 20; //마감시간

    public bool IsStoreOpen { get; private set; }
    public event Action<bool> OnStoreOpenStateChanged;

    private void Awake()
    {
        if (Instance!=null && Instance!=this) { Destroy(gameObject); return; }
        Instance = this;
    }

    private void Start()
    {
        if (TimeManager.Instance == null) return;
        TimeManager.Instance.OnHourChanged += HandleHourChanged;
        // 간판이 먼저 Start되어도 초기 영업 상태를 전달합니다.
        UpdateOpenState(TimeManager.Instance.CurrentHour, invokeEvent: true);
    }

    private void OnDestroy()
    {
        if (TimeManager.Instance != null)
            TimeManager.Instance.OnHourChanged -= HandleHourChanged;
    }

    private void HandleHourChanged()
    {
        UpdateOpenState(TimeManager.Instance.CurrentHour, invokeEvent: true);
    }

    private void UpdateOpenState(int hour, bool invokeEvent)
    {
        bool shouldBeOpen = hour >= openHour && hour < closeHour;
        if (shouldBeOpen == IsStoreOpen) return; 
        IsStoreOpen = shouldBeOpen;

        if (invokeEvent)
            OnStoreOpenStateChanged?.Invoke(IsStoreOpen);

        Debug.Log(IsStoreOpen ? "[StoreManager] 가게 개장" : "[StoreManager] 가게 마감");
    }
}
