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
    private GameObject allocationPage;
    private Button allocationTab;
    private Text allocationTabText;
    private Text allocationSummary;
    private readonly Text[] allocationRows = new Text[5];
    private readonly Button[] allocationButtons = new Button[5];
    private Manager lockOwner;
    private float nextRefresh;
    private float healthBarWidth;
    public bool IsOpen => panel != null && panel.activeSelf;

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
        BuildAllocationPage();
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
        if (Keyboard.current != null)
        {
            if (IsOpen && Keyboard.current.escapeKey.wasPressedThisFrame) Close();
            else if (Keyboard.current.lKey.wasPressedThisFrame && !IsTyping()) Toggle();
        }
        if (!IsOpen) return;
        FitWindow();
        // 음식의 남은 시간은 값 변경 이벤트 없이도 흐르므로 주기적으로 갱신합니다.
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
        if (!isActiveAndEnabled || stats == null || panel == null || IsOpen) return;
        // 조리/레시피북 등 다른 창이 가진 입력 잠금을 빼앗지 않습니다.
        var manager = Manager.Instance;
        if (manager != null && manager.isInteracting) return;
        lockOwner = manager;
        if (lockOwner != null) lockOwner.isInteracting = true;
        stats.GetComponentInChildren<PlayerAttack>()?.CancelAttack();
        stats.GetComponentInChildren<KnifeShoot>()?.CancelAim();
        panel.SetActive(true);
        if (allocationPage != null) allocationPage.SetActive(false);
        FitWindow();
        Refresh();
        if (foodScroll != null) foodScroll.verticalNormalizedPosition = 1;
    }

    public void Close()
    {
        if (panel != null) panel.SetActive(false);
        if (lockOwner != null) lockOwner.isInteracting = false;
        lockOwner = null;
        var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        if (selected != null && panel != null && selected.transform.IsChildOf(panel.transform))
            EventSystem.current.SetSelectedGameObject(null);
    }

    public void Refresh()
    {
        if (!IsOpen || stats == null) return;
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
            if (i < equipmentIcons.Length && equipmentIcons[i] != null)
            {
                equipmentIcons[i].sprite = item != null ? item.icon : null;
                equipmentIcons[i].enabled = item != null && item.icon != null;
            }
        }
        RefreshFoodEffects();
        RefreshAllocationPage();
    }

    private void BuildAllocationPage()
    {
        if (window == null || progression == null) return;

        allocationTab = CreateButton(window, "AllocationTab", "스탯 투자", 738, -94, 134, 34, ToggleAllocationPage);
        allocationTabText = allocationTab.GetComponentInChildren<Text>();

        allocationPage = new GameObject("StatAllocationPage", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        allocationPage.transform.SetParent(window, false);
        Place((RectTransform)allocationPage.transform, 20, -170, 860, 448);
        allocationPage.GetComponent<Image>().color = new Color(0.96f, 0.89f, 0.75f, 1f);

        allocationSummary = CreateText(allocationPage.transform, "AvailablePoints", 26, -20, 808, 42, 24, TextAnchor.MiddleLeft);
        CreateText(allocationPage.transform, "MilestoneNote", 26, -57, 808, 29, 16, TextAnchor.MiddleLeft).text =
            "각 능력치에 5점 투자하면 나중에 해당 스킬을 선택할 수 있어요.";

        string[] labels = { "근접 공격력  (+1)", "방어력  (+2%p)", "최대 체력  (+5)",
            "투척 공격력  (+1)", "요리  (높은 등급 확률 +2%p)" };
        for (int i = 0; i < labels.Length; i++)
        {
            int rowY = -99 - i * 63;
            GameObject row = new GameObject("AllocationRow" + i, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            row.transform.SetParent(allocationPage.transform, false);
            Place((RectTransform)row.transform, 24, rowY, 812, 56);
            row.GetComponent<Image>().color = i % 2 == 0
                ? new Color(0.87f, 0.77f, 0.60f, 1f) : new Color(0.91f, 0.82f, 0.67f, 1f);
            allocationRows[i] = CreateText(row.transform, "StatLabel", 14, -5, 640, 46, 19, TextAnchor.MiddleLeft);
            allocationRows[i].text = labels[i];
            InvestableStat stat = (InvestableStat)i;
            allocationButtons[i] = CreateButton(row.transform, "InvestButton", "+ 투자", 674, -10, 122, 36,
                () => { progression.TryInvest(stat); Refresh(); });
        }
        allocationPage.SetActive(false);
    }

    private void ToggleAllocationPage()
    {
        if (allocationPage == null) return;
        allocationPage.SetActive(!allocationPage.activeSelf);
        RefreshAllocationPage();
    }

    private void RefreshAllocationPage()
    {
        if (progression == null || allocationTabText == null) return;
        allocationTabText.text = allocationPage != null && allocationPage.activeSelf ? "능력치 보기" : "스탯 투자";
        allocationSummary.text = $"사용 가능한 포인트  {progression.AvailablePoints}   ·   처치 실패 보정  {progression.ConsecutiveFailures}/8";
        string[] labels = { "근접 공격력  (+1)", "방어력  (+2%p)", "최대 체력  (+5)",
            "투척 공격력  (+1)", "요리  (높은 등급 확률 +2%p)" };
        for (int i = 0; i < allocationRows.Length; i++)
        {
            InvestableStat stat = (InvestableStat)i;
            int invested = progression.GetInvested(stat);
            int towardSkill = invested % PlayerProgression.SkillMilestone;
            string milestone = invested > 0 && towardSkill == 0 ? "5점 달성 (스킬 추후)" : $"스킬 {towardSkill}/5";
            allocationRows[i].text = $"{labels[i]}   ·   투자 {invested}   ·   {milestone}";
            allocationButtons[i].interactable = progression.CanInvest(stat);
        }
    }

    private static void Place(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
    }

    private Text CreateText(Transform parent, string name, float x, float y, float width, float height,
        int fontSize, TextAnchor alignment)
    {
        GameObject child = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        child.transform.SetParent(parent, false);
        Place((RectTransform)child.transform, x, y, width, height);
        Text label = child.GetComponent<Text>();
        label.font = healthText != null ? healthText.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = fontSize;
        label.alignment = alignment;
        label.color = new Color(0.12f, 0.075f, 0.04f, 1f);
        label.raycastTarget = false;
        return label;
    }

    private Button CreateButton(Transform parent, string name, string caption, float x, float y,
        float width, float height, UnityEngine.Events.UnityAction onClick)
    {
        GameObject child = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        child.transform.SetParent(parent, false);
        Place((RectTransform)child.transform, x, y, width, height);
        child.GetComponent<Image>().color = new Color(0.22f, 0.48f, 0.38f, 1f);
        Button button = child.GetComponent<Button>();
        button.onClick.AddListener(onClick);
        Text label = CreateText(child.transform, "Label", 0, 0, width, height, 17, TextAnchor.MiddleCenter);
        label.text = caption;
        label.color = Color.white;
        return button;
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
        float scale = Mathf.Min(1, (available.rect.width - 24) / window.sizeDelta.x,
            (available.rect.height - 24) / window.sizeDelta.y);
        window.localScale = Vector3.one * Mathf.Max(0.05f, scale);
    }
}
