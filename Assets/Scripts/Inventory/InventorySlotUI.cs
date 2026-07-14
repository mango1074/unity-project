using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class InventorySlotUI : MonoBehaviour
{
    [SerializeField] private Image itemIcon;
    [SerializeField] private TMP_Text countText;

    public void Setup(Item item, int count)
    {
        itemIcon.sprite = item.icon;

        countText.text = count.ToString();

        countText.gameObject.SetActive(count >= 1);
    }
}