using TMPro;
using UnityEngine;

public class DefenceDisplayUI : MonoBehaviour
{
    [SerializeField] private TMP_Text defenceText;

    private void Update()
    {
        if (Manager.Instance == null || defenceText == null)
        {
            return;
        }

        defenceText.text = "방어력 " + Manager.Instance.defence.ToString("F1");
    }
}
