using UnityEngine;

public enum DishGrade
{
    None = 0,
    Failed = 1,
    Low = 2,
    Medium = 3,
    High = 4,
    Best = 5
}

public struct DishGradeChances
{
    public float failed;
    public float low;
    public float medium;
    public float high;
    public float best;
}

public static class DishGradeUtility
{
    public static DishGrade NormalizeForItem(Item item, DishGrade grade)
    {
        if (item == null || item.itemType != ItemType.Dish)
        {
            return DishGrade.None;
        }

        return grade == DishGrade.None ? DishGrade.Medium : grade;
    }

    public static string GetName(DishGrade grade)
    {
        switch (grade)
        {
            case DishGrade.Best:
                return "최상";
            case DishGrade.High:
                return "상급";
            case DishGrade.Medium:
                return "중급";
            case DishGrade.Low:
                return "하급";
            case DishGrade.Failed:
                return "실패";
            default:
                return "등급 없음";
        }
    }

    public static string GetStars(DishGrade grade)
    {
        switch (grade)
        {
            case DishGrade.Best:
                return "★★★★★";
            case DishGrade.High:
                return "★★★★☆";
            case DishGrade.Medium:
                return "★★★☆☆";
            case DishGrade.Low:
                return "★★☆☆☆";
            case DishGrade.Failed:
                return "★☆☆☆☆";
            default:
                return "☆☆☆☆☆";
        }
    }

    public static float GetPriceMultiplier(DishGrade grade)
    {
        switch (grade)
        {
            case DishGrade.Best:
                return 2.2f;
            case DishGrade.High:
                return 1.5f;
            case DishGrade.Medium:
                return 1f;
            case DishGrade.Low:
                return 0.7f;
            case DishGrade.Failed:
                return 0.35f;
            default:
                return 1f;
        }
    }

    public static int CalculatePrice(Item item, DishGrade grade, int priceAdjustment = 0)
    {
        if (item == null)
        {
            return 0;
        }

        DishGrade normalizedGrade = NormalizeForItem(item, grade);
        int basePrice = Mathf.Max(0, Mathf.RoundToInt(item.price * GetPriceMultiplier(normalizedGrade)));
        return (int)System.Math.Max(0L, System.Math.Min(int.MaxValue, (long)basePrice + priceAdjustment));
    }

    public static string FormatPrice(Item item, DishGrade grade, int priceAdjustment = 0)
    {
        int basePrice = CalculatePrice(item, grade);
        string adjustment = priceAdjustment == 0 ? string.Empty : $"({priceAdjustment:+0;-0})";
        return $"{basePrice}{adjustment}";
    }
}

public static class DishGradeExtensions
{
    // 등급을 별점 문자열로 변환 (예: High -> ★★★★☆)
    public static string ToStarString(this DishGrade grade)
    {
        return DishGradeUtility.GetStars(grade);
    }

    // 등급 이름과 별점을 함께 반환 (예: High -> 상급 ★★★★☆)
    public static string ToDisplayString(this DishGrade grade)
    {
        return $"{DishGradeUtility.GetName(grade)} {DishGradeUtility.GetStars(grade)}";
    }
}
