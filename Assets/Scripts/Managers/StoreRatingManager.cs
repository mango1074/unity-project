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

    [Tooltip("아직 서빙한 요리가 없을 때 보여줄 기본 평점")]
    [Range(0f, 10f)]
    [SerializeField] private float initialRating = 5f;

    [Tooltip("음식을 받지 못하고 떠난 손님을 몇 등급으로 칠지 정합니다.")]
    [SerializeField] private DishGrade customerLeftGrade = DishGrade.Failed;

    public float CurrentRating { get; private set; }
    internal const float EarlyCloseRatingCost = 0.5f;
    private const float PositiveReviewRecovery = 0.1f;
    internal float EarlyClosePenalty { get; private set; }

    // 평점에 반영된 요리 건수 (아직 0이면 기본 평점을 유지)
    public int RatedDishCount => recentDishGrades.Count;

    private readonly Queue<DishGrade> recentDishGrades = new Queue<DishGrade>();

    public event Action OnRatingChanged;

    // 튜토리얼 동안 평점이 내려가지 않게 한다.
    internal bool PreventDrop { get; set; }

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

        //초기설정
        CurrentRating = initialRating;
    }

    // 손님이 요리를 다 먹었을 때 호출해서 평점에 반영
    public void AddDishRating(DishGrade grade)
    {
        // None은 요리가 아닌 아이템(재료 등)이므로 평점에 반영하지 않는다
        if (grade == DishGrade.None)
        {
            return;
        }

        float ratingBefore = CurrentRating;
        DishGrade[] historyBefore = PreventDrop ? CaptureHistory() : null;
        float penaltyBefore = EarlyClosePenalty;
        if (grade >= DishGrade.High)
            EarlyClosePenalty = Mathf.Max(0f, EarlyClosePenalty - PositiveReviewRecovery);
        recentDishGrades.Enqueue(grade);

        while (recentDishGrades.Count > recentDishSampleSize)
        {
            recentDishGrades.Dequeue();
        }

        RecalculateRating();
        if (PreventDrop && CurrentRating < ratingBefore) RestoreHistory(historyBefore, penaltyBefore);
    }

    internal void ApplyEarlyClosePenalty()
    {
        EarlyClosePenalty = Mathf.Min(10f, EarlyClosePenalty + EarlyCloseRatingCost);
        RecalculateRating();
    }

    // 손님이 음식을 받지 못하고 떠났을 때 호출해서 평점에 반영
    public void AddCustomerLeftWithoutFood()
    {
        // 이탈도 최근 접객 기록의 한 건으로 세어, 서빙 실패와 같은 방식으로 평점을 깎습니다.
        AddDishRating(customerLeftGrade);
    }

    // 평점 기록 초기화 (새 게임 등에서 사용)
    public void ResetRating()
    {
        recentDishGrades.Clear();
        EarlyClosePenalty = 0f;
        RecalculateRating();
    }

    public DishGrade[] CaptureHistory() => recentDishGrades.ToArray();

    public void RestoreHistory(DishGrade[] grades, float earlyClosePenalty = 0f)
    {
        EarlyClosePenalty = earlyClosePenalty;
        recentDishGrades.Clear();
        foreach (DishGrade grade in grades)
        {
            recentDishGrades.Enqueue(grade);
            while (recentDishGrades.Count > recentDishSampleSize) recentDishGrades.Dequeue();
        }
        RecalculateRating();
    }

    private void RecalculateRating()
    {
        if (recentDishGrades.Count == 0)
        {
            CurrentRating = Mathf.Max(0f, initialRating - EarlyClosePenalty);
            OnRatingChanged?.Invoke();
            return;
        }

        float sum = 0f;

        foreach (DishGrade grade in recentDishGrades)
        {
            sum += (int)grade;
        }

        float averageGrade = sum / recentDishGrades.Count;      // DishGrade 기준 1~5
        float normalizedRating = (averageGrade - 1f) / 4f * 10f; // 0~10 점수로 변환

        CurrentRating = Mathf.Clamp(normalizedRating - EarlyClosePenalty, 0f, 10f);
        OnRatingChanged?.Invoke();
    }
}
