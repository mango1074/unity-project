using TMPro;
using UnityEngine;

public class StoreRatingDisplay : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI ratingText; // "가게 평점: X.X / 10.0" 표시용
    [SerializeField] private TextMeshProUGUI starText;   // 별점(★★★☆☆) 표시용 (선택)

    private void Start()
    {
        if (StoreRatingManager.Instance == null)
        {
            Debug.LogError("[StoreRatingDisplay] StoreRatingManager.Instance가 null입니다.");
            return;
        }

        StoreRatingManager.Instance.OnRatingChanged += UpdateRatingDisplay;
        UpdateRatingDisplay();
    }

    private void OnDestroy()
    {
        if (StoreRatingManager.Instance != null)
        {
            StoreRatingManager.Instance.OnRatingChanged -= UpdateRatingDisplay;
        }
    }

    private void UpdateRatingDisplay()
    {
        float rating = StoreRatingManager.Instance.CurrentRating;

        if (ratingText != null)
        {
            ratingText.text = $"가게 평점: {rating:F1} / 10.0";
        }

        if (starText != null)
        {
            starText.text = GetRatingGrade(rating).ToStarString();
        }
    }

    // 0~10 평점을 별점 표시용 등급(1~5)으로 되돌린다
    private static DishGrade GetRatingGrade(float rating)
    {
        int gradeValue = Mathf.Clamp(Mathf.RoundToInt(rating / 10f * 4f) + 1, 1, 5);
        return (DishGrade)gradeValue;
    }
}
