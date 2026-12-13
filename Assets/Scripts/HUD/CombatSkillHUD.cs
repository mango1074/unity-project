using UnityEngine;
using UnityEngine.UI;

/// 전투 기술 알림과 귀환석의 남은 집중 시간을 잠깐 표시한다.
[DisallowMultipleComponent]
public sealed class CombatSkillHUD : MonoBehaviour
{
    private PlayerCombatSkills skills;
    private PlayerRecovery recovery;
    private GameObject canvasRoot;
    private Text notice;

    private void Start()
    {
        skills = GetComponent<PlayerCombatSkills>();
        recovery = GetComponent<PlayerRecovery>();
        canvasRoot = new GameObject("Combat Skill Notices", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        var canvas = canvasRoot.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 25;
        var scaler = canvasRoot.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.matchWidthOrHeight = 0f;
        var toast = new GameObject("Skill notice", typeof(RectTransform), typeof(Text));
        toast.transform.SetParent(canvasRoot.transform, false);
        var rect = toast.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0, -160);
        rect.sizeDelta = new Vector2(720, 85);
        notice = toast.GetComponent<Text>();
        notice.font = GameFonts.Resolve(null);
        notice.fontSize = 24;
        notice.alignment = TextAnchor.MiddleCenter;
        notice.color = new Color32(255, 226, 166, 255);
        notice.raycastTarget = false;
        var outline = toast.AddComponent<Outline>();
        outline.effectColor = new Color(0.1f, 0.06f, 0.03f, 1f);
        outline.effectDistance = new Vector2(1, -1);
        canvasRoot.SetActive(false);
    }

    private void LateUpdate()
    {
        if (canvasRoot == null || skills == null) return;
        string message = recovery != null ? recovery.ReturnNotice : null;
        if (message == null && Time.unscaledTime < skills.NoticeUntil) message = skills.Notice;
        bool visible = !string.IsNullOrEmpty(message) &&
            Manager.Instance != null && Manager.Instance.CanAct && Time.timeScale > 0f &&
            !GameSaveManager.BlocksGameplayInput && !NpcServicePause.BlocksWorldInput;
        canvasRoot.SetActive(visible);
        if (visible) notice.text = message;
    }

    private void OnDisable() { if (canvasRoot != null) canvasRoot.SetActive(false); }
    private void OnDestroy() { if (canvasRoot != null) Destroy(canvasRoot); }
}
