using UnityEngine;

<<<<<<< Updated upstream
[CreateAssetMenu(fileName = "New Item", menuName = "Inventory/Item")]
public class Item : ScriptableObject
{
    public string itemName;
    public string description;
    public Sprite icon;
}
=======
[System.Serializable]
public class Item
{
    public string itemName;

    public string description;

    public Sprite icon;
}
>>>>>>> Stashed changes
