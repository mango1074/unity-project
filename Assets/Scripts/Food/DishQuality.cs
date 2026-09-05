// 요리 품질 등급 (숫자가 높을수록 좋은 품질)
public enum DishQuality
{
    Failed = 1,
    Poor = 2,
    Good = 3,
    Great = 4,
    Perfect = 5
}

public static class DishQualityExtensions
{
    private const int MaxStars = 5;

    // 등급을 별점 문자열로 변환 (예: Great -> ★★★★☆)
    public static string ToStarString(this DishQuality quality)
    {
        int filledStars = (int)quality;
        int emptyStars = MaxStars - filledStars;

        return new string('★', filledStars) + new string('☆', emptyStars);
    }
}
