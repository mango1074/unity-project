[System.Serializable]
public class InventorySlot
{
    public Item item;
    public DishGrade dishGrade;
    public int priceAdjustment;
    public int count;
    // One-based display position. Zero lets old saves and new stacks use the next open cell.
    internal int displayPosition;
}
