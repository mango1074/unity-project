using System;
using System.Collections.Generic;
using UnityEngine;

public class StoreRatingManager : MonoBehaviour
{
    public static StoreRatingManager Instance { get; private set; }

    [Header("평점 설정")]
    [Tooltip("평점 계산에 반영할 최근 요리 건수")]
    [Min(1)]
    [SerializeField] private int recentDishSampleSize = 20;

    public float CurrentRating { get; private set; }

    private readonly Queue<DishQuality> recentDishQualities = new Queue<DishQuality>();

    public event Action OnRatingChanged;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        transform.SetParent(null, true);
        DontDestroyOnLoad(gameObject);
    }

    // 손님이 요리를 다 먹었을 때 호출해서 평점에 반영
    public void AddDishRating(DishQuality quality)
    {
        recentDishQualities.Enqueue(quality);

        while (recentDishQualities.Count > recentDishSampleSize)
        {
            recentDishQualities.Dequeue();
        }

        RecalculateRating();
    }

    private void RecalculateRating()
    {
        if (recentDishQualities.Count == 0)
        {
            return;
        }

        float sum = 0f;

        foreach (DishQuality quality in recentDishQualities)
        {
            sum += (int)quality;
        }

        float averageQuality = sum / recentDishQualities.Count; // DishQuality 기준 1~5
        float normalizedRating = (averageQuality - 1f) / 4f * 10f; // 0~10 점수로 변환

        CurrentRating = Mathf.Clamp(normalizedRating, 0f, 10f);
        OnRatingChanged?.Invoke();
    }
}
