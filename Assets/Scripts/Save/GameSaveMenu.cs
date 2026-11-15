using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public sealed class GameSaveMenu : MonoBehaviour
{
    private GameSaveManager owner;
    private GameObject overlay, hud;
    private RectTransform card;
    private Text title, subtitle, notice, toast;
    private readonly List<GameObject> controls = new List<GameObject>();
    private Font font;
    private CanvasScaler scaler;
    private bool main, confirming, choosingSlots, savingSlots, quickSaving;
    private const float ToastDuration = 1.5f;
    private float toastUntil;
    private readonly Color accent = new Color(0.93f, 0.69f, 0.34f);

    public void Initialize(GameSaveManager manager)
    {
        owner = manager;
        font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Arial" }, 24);
        var canvasObject = new GameObject("SaveMenuCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30000;
        scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(960, 720);
        scaler.matchWidthOrHeight = 1;
        TavernUiTheme.ConfigureCanvas(scaler);
        overlay = Rect("MenuOverlay", canvasObject.transform).gameObject;
        Stretch(overlay.GetComponent<RectTransform>());
        overlay.AddComponent<Image>().color = new Color(0.065f, 0.085f, 0.10f, 0.97f);
        card = Rect("MenuCard", overlay.transform);
        card.sizeDelta = new Vector2(440, 570);
        card.gameObject.AddComponent<Image>().color = new Color(0.11f, 0.135f, 0.15f);
        var line = Rect("Accent", card);
        if (TavernUiTheme.Active)
        {
            card.sizeDelta = new Vector2(520, 650);
            TavernUiTheme.SkinDark(card.GetComponent<Image>());
            TavernUiTheme.AddCornerHerbs(card);
            if (TavernUiTheme.Garnish != null)
            {
                var garnish = Rect("TavernGarnish", card);
                garnish.anchoredPosition = new Vector2(0, -287);
                garnish.sizeDelta = new Vector2(110, 46);
                var image = garnish.gameObject.AddComponent<Image>();
                image.sprite = TavernUiTheme.Garnish;
                image.preserveAspect = true;
                image.raycastTarget = false;
            }
        }
        line.sizeDelta = new Vector2(60, 4); line.anchoredPosition = new Vector2(0, 240);
        line.gameObject.AddComponent<Image>().color = accent;
        title = Label("Title", card, new Vector2(0, 199), new Vector2(400, 50), 32, accent);
        subtitle = Label("Subtitle", card, new Vector2(0, 154), new Vector2(396, 42), 16, Color.white);
        notice = Label("Notice", card, new Vector2(0, -226), new Vector2(392, 70), 15, new Color(0.75f, 0.8f, 0.81f));
        if (TavernUiTheme.Active)
        {
            title.rectTransform.anchoredPosition = new Vector2(0, 200);
            title.color = TavernUiTheme.Gold;
            subtitle.color = TavernUiTheme.Cream;
            notice.color = TavernUiTheme.Cream;
            line.anchoredPosition = new Vector2(0, 230);
            line.sizeDelta = new Vector2(96, 3);
            if (TavernUiTheme.Emblem != null)
            {
                var emblem = Rect("TavernEmblem", card);
                emblem.anchoredPosition = new Vector2(0, 274);
                emblem.sizeDelta = new Vector2(72, 72);
                var image = emblem.gameObject.AddComponent<Image>();
                image.sprite = TavernUiTheme.Emblem;
                image.preserveAspect = true;
                image.raycastTarget = false;
            }
        }
        hud = Rect("SaveNotice", canvasObject.transform).gameObject;
        var hudRect = hud.GetComponent<RectTransform>();
        hudRect.anchorMin = hudRect.anchorMax = new Vector2(0.5f, 1);
        hudRect.anchoredPosition = new Vector2(0, -40); hudRect.sizeDelta = new Vector2(640, 55);
        hud.AddComponent<Image>().color = new Color(0.07f, 0.1f, 0.12f, 0.95f);
        TavernUiTheme.SkinDark(hud.GetComponent<Image>());
        toast = Label("Text", hud.transform, Vector2.zero, new Vector2(615, 50), 17, Color.white);
        hud.SetActive(false);
        if (EventSystem.current == null)
            new GameObject("SaveMenuEventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule)).transform.SetParent(transform, false);
    }

    private void Update()
    {
        if (scaler != null) scaler.matchWidthOrHeight = Screen.width / (float)Mathf.Max(1, Screen.height) >= 960f / 720f ? 1 : 0;
        if (hud != null && hud.activeSelf && Time.unscaledTime >= toastUntil) hud.SetActive(false);
    }

    public void ShowMain()
    {
        main = true;
        quickSaving = false;
        overlay.GetComponent<Image>().color = TavernUiTheme.Active
            ? new Color32(29, 20, 25, 255) : new Color(0.065f, 0.085f, 0.10f, 1);
        Begin("몬슐랭", "몬스터를 사냥하고, 재료를 모아 식당을 꾸려 보세요");
        int row = 0;
        if (owner.HasSession) AddButton("진행 중인 게임으로 돌아가기", row++, owner.ResumeGame);
        AddButton("새 게임", row++, () =>
        {
            if (owner.HasSession) Confirm("새 게임을 시작할까요?", "저장하지 않은 진행 상황은 사라집니다.", owner.NewGame);
            else owner.NewGame();
        });
        AddButton("이어하기", row++, ConfirmLoad);
        AddButton("게임 종료", row, ConfirmQuit);
    }

    public void ShowPause()
    {
        main = false;
        quickSaving = false;
        ApplyPauseShade();
        string saveHint = owner.CurrentSlot > 0 ? $"F5 슬롯 {owner.CurrentSlot} 저장" : "F5 저장 슬롯 선택";
        Begin("잠깐 쉬어가기", $"{saveHint}  ·  F9 불러올 슬롯 선택  ·  Esc 돌아가기");
        AddButton("계속하기", 0, owner.ResumeGame);
        AddButton("저장하기", 1, () => ShowSlots(true));
        AddButton("불러오기", 2, ConfirmLoad);
        AddButton("메인 화면", 3, owner.ShowMainMenu);
        AddButton("게임 종료", 4, ConfirmQuit);
    }

    private void ApplyPauseShade()
    {
        overlay.GetComponent<Image>().color = TavernUiTheme.Active
            ? TavernUiTheme.Shade : new Color(0.065f, 0.085f, 0.10f, 0.95f);
    }

    public void ConfirmLoad()
    {
        if (!owner.MenuVisible) owner.ShowPauseMenu();
        if (!owner.MenuVisible) return;
        ShowSlots(false);
    }

    internal void ShowQuickSaveSlots()
    {
        main = false;
        quickSaving = true;
        ApplyPauseShade();
        ShowSlots(true);
    }

    private void ShowSlots(bool saving)
    {
        Begin(saving ? "저장 슬롯 선택" : "불러올 슬롯 선택", "슬롯마다 별도로 저장됩니다. 기존 저장은 슬롯 1이에요.");
        choosingSlots = true;
        savingSlots = saving;
        for (int i = 1; i <= GameSaveManager.SlotCount; i++)
        {
            int slot = i;
            bool readable = owner.TryReadSlot(slot, out GameSaveData data, out string message);
            bool exists = owner.SlotHasFiles(slot);
            string caption = $"슬롯 {slot} · " + (readable ? $"{data.year}년 {data.day}일 · {data.money:N0}원" :
                exists ? "읽을 수 없는 저장" : "비어 있음");
            if (readable && DateTime.TryParse(data.savedAtUtc, out DateTime savedAt))
                caption += "\n" + savedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm") + (message.Contains("백업") ? " · 백업" : "");
            AddButton(caption, slot - 1, () =>
            {
                if (saving)
                {
                    if (exists) Confirm($"슬롯 {slot}에 덮어쓸까요?", "이 슬롯의 현재 저장을 교체합니다.", () => SaveToSlot(slot));
                    else SaveToSlot(slot);
                }
                else if (owner.HasSession)
                    Confirm($"슬롯 {slot}을 불러올까요?", "저장하지 않은 진행 상황은 사라집니다.", () => owner.LoadGame(slot));
                else owner.LoadGame(slot);
            }, saving || readable);
        }
        AddButton("뒤로", 3, ReturnToMenu);
    }

    private void SaveToSlot(int slot)
    {
        if (!owner.SaveGame(slot))
        {
            ShowSlots(true);
            return;
        }

        if (quickSaving)
        {
            ResumeAfterQuickSave();
            RefreshNotice();
        }
        else ShowPause();
    }

    private void ConfirmQuit()
    {
        Confirm("게임을 종료할까요?", "자동 저장하지 않아요. 필요하면 먼저 저장해 주세요.", () =>
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        });
    }

    private void Confirm(string heading, string description, Action action)
    {
        bool returnToSlots = choosingSlots;
        Begin(heading, description);
        confirming = true;
        AddButton("확인", 1, action);
        AddButton("취소", 2, () => { if (returnToSlots) ShowSlots(savingSlots); else ReturnToMenu(); });
        choosingSlots = returnToSlots;
    }

    private void ReturnToMenu()
    {
        if (quickSaving) ResumeAfterQuickSave();
        else if (main) ShowMain();
        else ShowPause();
    }

    private void ResumeAfterQuickSave()
    {
        quickSaving = false;
        owner.ResumeGame();
    }
    public void CancelOrResume()
    {
        if (confirming && choosingSlots) ShowSlots(savingSlots);
        else if (confirming || choosingSlots) ReturnToMenu();
        else owner.ResumeGame();
    }
    public void ShowLoading() { Begin("불러오는 중…", "씬과 진행 상태를 준비하고 있어요"); }
    public void Hide() { overlay.SetActive(false); EventSystem.current?.SetSelectedGameObject(null); }

    public void RefreshNotice()
    {
        if (notice == null) return;
        notice.text = owner.Notice;
        if (!owner.MenuVisible)
        {
            toast.text = owner.Notice;
            toastUntil = Time.unscaledTime + ToastDuration;
            hud.SetActive(true);
        }
    }

    private void Begin(string heading, string description)
    {
        foreach (GameObject control in controls) { control.SetActive(false); Destroy(control); }
        controls.Clear();
        confirming = false;
        choosingSlots = false;
        overlay.SetActive(true);
        hud.SetActive(false);
        title.text = heading;
        subtitle.text = description;
        notice.text = owner.Notice;
        EventSystem.current?.SetSelectedGameObject(null);
    }

    private void AddButton(string caption, int row, Action action, bool enabled = true)
    {
        var rect = Rect(caption, card);
        rect.sizeDelta = new Vector2(350, 48);
        rect.anchoredPosition = new Vector2(0, 100 - row * 57);
        var image = rect.gameObject.AddComponent<Image>();
        image.color = new Color(0.21f, 0.25f, 0.27f);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        var colors = button.colors;
        colors.highlightedColor = new Color(1.25f, 1.2f, 1.1f);
        colors.pressedColor = new Color(0.7f, 0.7f, 0.7f);
        button.colors = colors;
        button.interactable = enabled;
        button.onClick.AddListener(() => { if (!owner.IsBusy) action(); });
        Label("Label", rect, Vector2.zero, new Vector2(335, 43), 20, enabled ? Color.white : Color.gray).text = caption;
        TavernUiTheme.SkinButton(button);
        controls.Add(rect.gameObject);
    }

    private Text Label(string name, Transform parent, Vector2 position, Vector2 size, int fontSize, Color color)
    {
        var rect = Rect(name, parent);
        rect.anchoredPosition = position; rect.sizeDelta = size;
        Text text = rect.gameObject.AddComponent<Text>();
        text.font = font; text.fontSize = fontSize; text.color = color;
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = Mathf.Max(12, fontSize - 8);
        text.resizeTextMaxSize = fontSize;
        text.alignment = TextAnchor.MiddleCenter;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.raycastTarget = false;
        return text;
    }

    private static RectTransform Rect(string name, Transform parent)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        return rect;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}
