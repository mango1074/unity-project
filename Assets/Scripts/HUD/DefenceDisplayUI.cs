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

        float defence = Manager.Instance.Stats != null ? Manager.Instance.Stats.Current.defence : Manager.Instance.defence;
        defenceText.text = "방어력 " + defence.ToString("F1") + "%";
    }
}
