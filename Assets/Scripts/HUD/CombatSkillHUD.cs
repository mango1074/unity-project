using UnityEngine;
using UnityEngine.UI;

/// 습득/사용 불가 알림만 잠깐 표시한다. 상시 패널, 게이지, K키 기록 창은 사용하지 않는다.
[DisallowMultipleComponent]
public sealed class CombatSkillHUD : MonoBehaviour
{
    private PlayerCombatSkills skills;
    private GameObject canvasRoot;
    private Text notice;

    private void Start()
    {
        skills = GetComponent<PlayerCombatSkills>();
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
        bool visible = !string.IsNullOrEmpty(skills.Notice) && Time.unscaledTime < skills.NoticeUntil &&
            Manager.Instance != null && Manager.Instance.CanAct && Time.timeScale > 0f &&
            !GameSaveManager.BlocksGameplayInput && !NpcServicePause.BlocksWorldInput;
        canvasRoot.SetActive(visible);
        if (visible) notice.text = skills.Notice;
    }

    private void OnDisable() { if (canvasRoot != null) canvasRoot.SetActive(false); }
    private void OnDestroy() { if (canvasRoot != null) Destroy(canvasRoot); }
}
