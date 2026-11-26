using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>L로 여는 스탯창. 계산은 PlayerStats에 맡기고 투자 입력과 결과를 표시합니다.</summary>
[DisallowMultipleComponent]
public class PlayerStatsWindow : MonoBehaviour
{
    [SerializeField] private PlayerStats stats;
    [SerializeField] private GameObject panel;
    [SerializeField] private RectTransform window;
    [SerializeField] private Button closeButton;
    [SerializeField] private Text healthText;
    [SerializeField] private Image healthFill;
    [SerializeField] private Text[] statValues;
    [SerializeField] private Text[] equipmentNames;
    [SerializeField] private Image[] equipmentIcons;
    [SerializeField] private Text foodEffectsText;
    [SerializeField] private ScrollRect foodScroll;

    private PlayerHealth health;
    private EquipmentManager equipment;
    private PlayerFoodConsumer consumer;
    private PlayerProgression progression;
    private StatProgressionView progressionView;
    private StatJournalOverview journalOverview;
    private Manager lockOwner;
    private JournalMenu journal;
    private bool ownsPause;
    private float previousTimeScale;
    private float nextRefresh;
    private float healthBarWidth;
    public bool IsOpen => panel != null && panel.activeSelf;

    internal bool CanShowInJournal => isActiveAndEnabled && stats != null && panel != null && window != null;
    internal RectTransform JournalWindow => window;

    internal void AttachJournal(JournalMenu owner)
    {
        journal = owner;
        var footer = window != null ? window.Find("Footer")?.GetComponent<Text>() : null;
        if (footer != null) footer.text = "Esc 닫기   ·   메뉴를 연 동안 게임 일시정지";
        var label = closeButton != null ? closeButton.GetComponentInChildren<Text>(true) : null;
        if (label != null) label.text = "닫기 [Esc]";
    }

    internal void SetJournalVisible(bool visible)
    {
        if (visible) ShowPanel();
        else
        {
            journalOverview?.ClearHover();
            if (panel != null) panel.SetActive(false);
        }
    }

    internal void CancelPlayerActions()
    {
        stats.GetComponentInChildren<PlayerAttack>()?.CancelAttack();
        stats.GetComponentInChildren<KnifeShoot>()?.CancelAim();
    }

    private void Awake()
    {
        if (healthFill != null) healthBarWidth = healthFill.rectTransform.sizeDelta.x;
        if (stats == null && Manager.Instance != null) stats = Manager.Instance.Stats;
        if (stats != null)
        {
            health = stats.GetComponent<PlayerHealth>();
            equipment = stats.GetComponent<EquipmentManager>();
            consumer = stats.GetComponent<PlayerFoodConsumer>();
            progression = stats.GetComponent<PlayerProgression>();
        }
        if (window != null && progression != null)
            progressionView = new StatProgressionView(window,
                GameFonts.Resolve(healthText != null ? healthText.font : null), progression);
        if (panel != null) panel.SetActive(false);
        closeButton?.onClick.AddListener(Close);
    }

    private void OnEnable()
    {
        if (stats != null) stats.Changed += Refresh;
        if (health != null) health.Changed += Refresh;
        if (progression != null) progression.Changed += Refresh;
    }

    private void OnDisable()
    {
        if (stats != null) stats.Changed -= Refresh;
        if (health != null) health.Changed -= Refresh;
        if (progression != null) progression.Changed -= Refresh;
        Close();
    }

    private void OnDestroy() => closeButton?.onClick.RemoveListener(Close);

    private void Update()
    {
        if (journal == null && Keyboard.current != null)
        {
            if (IsOpen && Keyboard.current.escapeKey.wasPressedThisFrame) Close();
            else if (Keyboard.current.lKey.wasPressedThisFrame && !IsTyping()) Toggle();
        }
        if (!IsOpen)
        {
            if (ownsPause) Close();
            return;
        }
        FitWindow();
        // 게임 시간이 정지해도 UI는 계속 갱신합니다.
        if (Time.unscaledTime >= nextRefresh)
        {
            Refresh();
            nextRefresh = Time.unscaledTime + 0.2f;
        }
    }

    private static bool IsTyping()
    {
        var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        return selected != null && (selected.GetComponent<InputField>() != null ||
            selected.GetComponent<TMPro.TMP_InputField>() != null);
    }

    public void Toggle()
    {
        if (IsOpen) Close();
        else Open();
    }

    public void Open()
    {
        if (journal != null)
        {
            journal.Open(JournalMenu.Page.Stats);
            return;
        }
        if (!isActiveAndEnabled || stats == null || panel == null || IsOpen) return;
        if (ownsPause) Close();
        // 조리/레시피북 등 다른 창이 가진 입력 잠금을 빼앗지 않습니다.
        var manager = Manager.Instance;
        if (manager != null && manager.isInteracting) return;
        lockOwner = manager;
        if (lockOwner != null) lockOwner.isInteracting = true;
        CancelPlayerActions();
        previousTimeScale = Time.timeScale;
        ownsPause = true;
        Time.timeScale = 0f;
        ShowPanel();
    }

    private void ShowPanel()
    {
        if (journal != null && journalOverview == null && healthText != null)
        {
            journalOverview = new StatJournalOverview(window, healthText.font);
            progressionView?.AttachJournalOverview(journalOverview.Body);
        }

        panel.SetActive(true);
        progressionView?.Hide();
        FitWindow();
        Refresh();
        if (journalOverview != null) journalOverview.ResetFoodScroll();
        else if (foodScroll != null) foodScroll.verticalNormalizedPosition = 1;
    }

    public void Close()
    {
        if (journal != null)
        {
            journal.Close();
            return;
        }
        if (panel != null) panel.SetActive(false);
        if (ownsPause)
        {
            Time.timeScale = previousTimeScale;
            ownsPause = false;
        }
        if (lockOwner != null) lockOwner.isInteracting = false;
        lockOwner = null;
        var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        if (selected != null && panel != null && selected.transform.IsChildOf(panel.transform))
            EventSystem.current.SetSelectedGameObject(null);
    }

    public void Refresh()
    {
        if (!IsOpen || stats == null) return;
        if (journalOverview != null)
        {
            journalOverview.Refresh(stats, health, equipment, consumer);
            progressionView?.Refresh();
            return;
        }

        StatValues v = stats.Current;
        if (healthText != null)
            healthText.text = health != null
                ? $"체력  {health.Current:0.#} / {health.Maximum:0.#}" + (health.IsDead ? "   ·   사망" : "")
                : $"최대 체력  {v.maxHealth:0.#}";
        if (healthFill != null)
        {
            float ratio = health != null ? Mathf.Clamp01(health.Current / health.Maximum) : 1;
            // 단색 Image는 스프라이트 없이 fillAmount가 적용되지 않아 막대의 너비를 직접 조절합니다.
            healthFill.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, healthBarWidth * ratio);
        }
        string[] values = { v.maxHealth.ToString("0.#"), v.meleeDamage.ToString("0.#"),
            v.throwDamage.ToString("0.#"), v.defence.ToString("0.#") + "%",
            v.criticalChance.ToString("0.#") + "%", "× " + v.criticalMultiplier.ToString("0.##"),
            v.moveSpeed.ToString("0.##"), v.attackInterval.ToString("0.##") + "초" };
        for (int i = 0; i < statValues.Length && i < values.Length; i++)
            if (statValues[i] != null) statValues[i].text = values[i];
        for (int i = 0; i < equipmentNames.Length; i++)
        {
            Item item = equipment != null ? equipment.GetEquipped((EquipmentSlotType)i) : null;
            if (equipmentNames[i] != null) equipmentNames[i].text = item != null ? item.itemName : "미장착";
            if (equipmentNames[i] != null) equipmentNames[i].color = EquipmentRarityStyle.NameColor(item, true);
            if (i < equipmentIcons.Length && equipmentIcons[i] != null)
            {
                equipmentIcons[i].sprite = item != null ? item.icon : null;
                equipmentIcons[i].enabled = item != null && item.icon != null;
            }
        }
        RefreshFoodEffects();
        progressionView?.Refresh();
    }


    private void RefreshFoodEffects()
    {
        if (foodEffectsText == null) return;
        var text = new StringBuilder();
        if (consumer != null && consumer.Foods != null)
        {
            foreach (FoodBuffData effect in consumer.Foods)
            {
                if (effect == null || effect.food == null) continue;
                float seconds = stats.GetRemainingSeconds("Food:" + effect.food.itemId);
                if (seconds <= 0) continue;
                if (text.Length > 0) text.AppendLine();
                text.Append(effect.food.itemName).Append("  ·  ").Append(Mathf.CeilToInt(seconds)).AppendLine("초");
                var b = effect.bonus;
                AppendBonus(text, "최대 체력", b.maxHealth);
                AppendBonus(text, "근접", b.meleeDamage);
                AppendBonus(text, "투척", b.throwDamage);
                AppendBonus(text, "방어", b.defence, "%p");
                AppendBonus(text, "치명타 확률", b.criticalChance, "%p");
                AppendBonus(text, "치명타 배율", b.criticalMultiplier);
                AppendBonus(text, "이동", b.moveSpeed);
                AppendBonus(text, "공격 간격", b.attackInterval, "초");
                text.AppendLine();
            }
        }
        foodEffectsText.text = text.Length > 0 ? text.ToString().TrimEnd() : "적용 중인 음식 효과가 없어요.\n음식을 손에 들고 F로 먹을 수 있어요.";
        if (foodScroll != null && foodScroll.viewport != null)
            foodEffectsText.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                Mathf.Max(foodScroll.viewport.rect.height, foodEffectsText.preferredHeight + 8));
    }

    private static void AppendBonus(StringBuilder text, string name, float value, string unit = "")
    {
        if (Mathf.Approximately(value, 0)) return;
        text.Append(name).Append(' ').Append(value.ToString("+0.##;-0.##")).Append(unit).Append("   ");
    }

    private void FitWindow()
    {
        if (window == null || panel == null) return;
        var available = panel.transform as RectTransform;
        if (available == null || available.rect.width <= 0 || available.rect.height <= 0) return;
        if (journal != null)
        {
            JournalMenu.FitPage(window, available);
            return;
        }
        float scale = Mathf.Min(1, (available.rect.width - 24) / window.sizeDelta.x,
            (available.rect.height - 24) / window.sizeDelta.y);
        window.localScale = Vector3.one * Mathf.Max(0.05f, scale);
    }
}
