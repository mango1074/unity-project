using UnityEngine;
using UnityEngine.UI;

public class StatHUD : MonoBehaviour
{
    public enum InfoType{HealthText, HealthSlider};
    public InfoType type;

    Text myText;
    Slider mySlider;

    void Awake()
    {
        myText = GetComponent<Text>();
        mySlider = GetComponent<Slider>();
    }

    void LateUpdate()
    {
        if (Manager.Instance == null)
        {
            return;
        }

        float curHealth = Manager.Instance.health;
        float maxHealth = Manager.Instance.maxhealth;

        switch (type)
        {
            case InfoType.HealthSlider:
                if (mySlider != null)
                {
                    mySlider.value = maxHealth > 0f
                        ? Mathf.Clamp01(curHealth / maxHealth)
                        : 0f;
                }
                break;

            case InfoType.HealthText:
                if (myText != null)
                {
                    float displayedHealth = Mathf.Max(0f, curHealth);
                    myText.text = $"{displayedHealth:F1}/{maxHealth:F1}";
                }
                break;
        }
    }
}
