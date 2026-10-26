using UnityEngine;
using UnityEngine.UI;

/// 실제로 소환된 보스 한 마리의 체력을 표시한다. 플레이어 StatHUD와 독립적이다.
[DisallowMultipleComponent, RequireComponent(typeof(CanvasGroup))]
public class BossHealthHUD : MonoBehaviour
{
    [SerializeField] private Slider healthSlider;
    [SerializeField] private Text healthText;
    private CanvasGroup visibility;
    private Enemy observedBoss;

    private void Awake()
    {
        visibility = GetComponent<CanvasGroup>();
        visibility.interactable = false;
        visibility.blocksRaycasts = false;
        Refresh();
    }

    public void Show(Enemy boss)
    {
        observedBoss = boss;
        Refresh();
    }

    // 공유 HUD를 사용하는 경우 다른 전투의 보스 표시까지 숨기지 않는다.
    public void Hide(Enemy boss)
    {
        if (observedBoss != boss) return;
        observedBoss = null;
        Refresh();
    }

    private void LateUpdate() => Refresh();

    private void Refresh()
    {
        if (visibility == null) visibility = GetComponent<CanvasGroup>();
        bool visible = observedBoss != null && !observedBoss.IsDead
            && observedBoss.isActiveAndEnabled;
        visibility.alpha = visible ? 1f : 0f;
        if (!visible) return;

        float maximum = observedBoss.MaximumHealth;
        float current = Mathf.Clamp(observedBoss.CurrentHealth, 0f, Mathf.Max(0f, maximum));
        if (healthSlider != null)
            healthSlider.normalizedValue = maximum > 0f ? current / maximum : 0f;
        if (healthText != null) healthText.text = $"{current:F1}/{maximum:F1}";
    }
}
