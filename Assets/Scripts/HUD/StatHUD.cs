using UnityEngine;
using UnityEngine.UI;

public class StatHUD : MonoBehaviour
{
    public enum InfoType{HealthText, HealthSlider};
    public InfoType type;

    Text myText;
    Slider mySlider;
    private PlayerHealth observedHealth;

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

        PlayerHealth health = Manager.Instance.Vitality;
        if (health != observedHealth)
        {
            if (observedHealth != null) observedHealth.Changed -= Refresh;
            observedHealth = health;
            if (observedHealth != null) observedHealth.Changed += Refresh;
            Refresh();
        }
        // 기존 씬은 호환 경로를 사용하고, 새 체력 시스템은 변경 알림으로 갱신합니다.
        if (observedHealth == null) Refresh();
    }

    private void OnDisable()
    {
        if (observedHealth != null) observedHealth.Changed -= Refresh;
        observedHealth = null;
    }

    private void Refresh()
    {
        if (Manager.Instance == null) return;
        float curHealth = observedHealth != null ? observedHealth.Current : Manager.Instance.health;
        float maxHealth = observedHealth != null ? observedHealth.Maximum : Manager.Instance.maxhealth;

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
