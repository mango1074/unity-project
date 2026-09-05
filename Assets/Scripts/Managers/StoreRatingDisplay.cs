using TMPro;
using UnityEngine;

public class StoreRatingDisplay : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI ratingText; // "가게 평점: X.X / 10.0" 표시용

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
        if (ratingText == null) return;

        float rating = StoreRatingManager.Instance.CurrentRating;
        ratingText.text = $"가게 평점: {rating:F1} / 10.0";
    }
}
