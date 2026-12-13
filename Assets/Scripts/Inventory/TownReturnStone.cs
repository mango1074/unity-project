using UnityEngine;

/// 손에 든 채 반복 사용하는 귀환석. 구매 금액은 Item의 price를 사용한다.
public sealed class TownReturnStone : Item
{
    [Header("대장간 구매 재료")]
    public Item material;
    [Min(1)] public int materialCount = 6;

    [Tooltip("마을로 귀환하기 위해 움직이거나 피해를 받지 않고 집중해야 하는 시간(초)")]
    [Min(0.1f)] public float channelSeconds = 5f;

    public BlacksmithRecipe PurchaseRecipe() => new BlacksmithRecipe
    {
        equipment = this,
        price = this.price,
        material = this.material,
        materialCount = this.materialCount
    };
}
