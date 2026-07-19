using UnityEngine;
using TMPro;

public class TooltipUI : MonoBehaviour
{
    public static TooltipUI Instance;

    [SerializeField] private GameObject panel;
    [SerializeField] private TMP_Text tooltipText;

    private RectTransform rectTransform;

    private void Awake()
    {
        Instance = this;
        rectTransform = panel.GetComponent<RectTransform>();
        panel.SetActive(false);
    }

    public void Show(string content, Vector3 worldPosition)
    {
        panel.SetActive(true);
        tooltipText.text = content;
        rectTransform.position = worldPosition;
    }

    public void Hide()
    {
        panel.SetActive(false);
    }
}