using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Shows the existing save slots inside the tavern journal.</summary>
internal sealed class SaveJournalView
{
    private readonly JournalMenu journal;
    private readonly Font font;
    private readonly RectTransform panel;
    private readonly Text status;
    private readonly SlotRow[] slots = new SlotRow[GameSaveManager.SlotCount];
    private SlotRow pendingSlot;
    private Action confirmAction;

    internal RectTransform Window { get; }
    internal bool IsOpen => panel != null && panel.gameObject.activeSelf;
    internal bool IsConfirming => pendingSlot != null;

    internal SaveJournalView(Transform parent, Vector2 size, Font font, JournalMenu journal)
    {
        this.journal = journal;
        this.font = font;

        panel = Rect(parent, "SaveJournalPanel", 0, 0, 0, 0);
        Stretch(panel);
        TavernUiTheme.SkinJournalBackdrop(panel.gameObject.AddComponent<Image>());

        Window = Rect(panel, "SaveJournalWindow", 0, 0, size.x, size.y);
        Window.anchorMin = Window.anchorMax = Window.pivot = new Vector2(0.5f, 0.5f);
        TavernUiTheme.SkinDark(Window.gameObject.AddComponent<Image>());
        var paper = Rect(Window, "LedgerPaper", 14, 14, size.x - 28, size.y - 28);
        TavernUiTheme.SkinLedgerPaper(paper.gameObject.AddComponent<Image>());
        TavernUiTheme.AddCornerHerbs(Window);

        var header = Wood(Window, "Header", 14, 14, size.x - 28, 66);
        Label(header, "Title", "세이브 · 로드", 19, 0, 500, 66, 30, TavernUiTheme.Cream);
        MakeButton(header, "Close", "닫기", size.x - 126, 15, 83, 36, CloseOrCancel);

        for (int i = 0; i < slots.Length; i++)
        {
            int slot = i + 1;
            var row = Wood(Window, "Slot" + slot, 40, 110 + i * 131, size.x - 80, 115);
            var number = Rect(row, "Number", 15, 18, 83, 79);
            TavernUiTheme.SkinInset(number.gameObject.AddComponent<Image>());
            Label(number, "Label", slot.ToString("00"), 0, 0, 83, 79, 31, TavernUiTheme.Ink, TextAnchor.MiddleCenter);

            slots[i] = new SlotRow
            {
                Summary = Label(row, "Summary", "", 120, 18, 510, 34, 23, TavernUiTheme.Cream),
                Detail = Label(row, "Detail", "", 120, 55, 510, 40, 16, TavernUiTheme.Gold),
                Save = MakeButton(row, "Save", "저장하기", size.x - 407, 32, 140, 50, () => SelectSave(slot)),
                Load = MakeButton(row, "Load", "불러오기", size.x - 251, 32, 140, 50, () => SelectLoad(slot)),
                Cancel = MakeButton(row, "Cancel", "취소", size.x - 407, 32, 140, 50, CancelConfirmation),
                Confirm = MakeButton(row, "Confirm", "확인", size.x - 251, 32, 140, 50, RunConfirmation)
            };
            var buttons = slots[i];
            buttons.ConfirmLabel = buttons.Confirm.GetComponentInChildren<Text>();
            buttons.Detail.resizeTextForBestFit = true;
            buttons.Detail.resizeTextMinSize = 13;
            buttons.Detail.resizeTextMaxSize = 16;
            buttons.Cancel.gameObject.SetActive(false);
            buttons.Confirm.gameObject.SetActive(false);
        }

        var notice = Rect(Window, "StatusFrame", 40, 510, size.x - 80, 92);
        TavernUiTheme.SkinSolidInset(notice.gameObject.AddComponent<Image>(), TavernUiTheme.SlotPaper);
        status = Label(notice, "Status", "", 18, 8, size.x - 116, 76, 17, TavernUiTheme.Ink);
        notice.gameObject.SetActive(false);

        panel.gameObject.SetActive(false);
    }

    internal void SetVisible(bool visible)
    {
        CancelConfirmation();
        panel.gameObject.SetActive(visible);
        if (!visible) return;
        Fit();
        RefreshSlots();
        SetStatus(null);
    }

    internal void Fit()
    {
        if (panel.rect.width > 0 && panel.rect.height > 0) JournalMenu.FitPage(Window, panel);
    }

    internal void CancelConfirmation()
    {
        if (!IsConfirming) return;
        var row = pendingSlot;
        pendingSlot = null;
        confirmAction = null;
        row.Cancel.gameObject.SetActive(false);
        row.Confirm.gameObject.SetActive(false);
        row.Save.gameObject.SetActive(true);
        row.Load.gameObject.SetActive(true);
        RefreshSlots();
        SetStatus(null);
        EventSystem.current?.SetSelectedGameObject(null);
    }

    private void RefreshSlots()
    {
        var saves = GameSaveManager.Instance;
        for (int i = 0; i < slots.Length; i++)
        {
            int slot = i + 1;
            var row = slots[i];
            row.Save.interactable = !IsConfirming && saves != null && saves.HasSession && !saves.IsBusy;
            row.Load.interactable = false;
            if (saves == null)
            {
                row.Summary.text = $"슬롯 {slot}";
                row.Detail.text = "저장 시스템을 찾을 수 없어요.";
                continue;
            }

            bool readable = saves.TryReadSlot(slot, out var data, out string message);
            row.Summary.text = $"슬롯 {slot}" + (saves.CurrentSlot == slot ? "  ·  현재 슬롯" : "");
            row.Load.interactable = row.Save.interactable && readable;
            if (!readable)
            {
                row.Detail.text = saves.SlotHasFiles(slot) ? "불러올 수 없음\n" + message : "비어 있음";
                continue;
            }

            row.Detail.text = $"{data.year}년 {data.month}월 {data.day}일   ·   {data.money:N0}원";
            if (DateTime.TryParse(data.savedAtUtc, out DateTime savedAt))
                row.Detail.text += "\n" + savedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm");
            if (message.Contains("백업")) row.Detail.text += "   ·   백업";
        }
    }

    private void SelectSave(int slot)
    {
        var saves = GameSaveManager.Instance;
        if (IsConfirming || saves == null) return;
        if (saves.SlotHasFiles(slot))
            Confirm(slot, true, $"슬롯 {slot}의 기존 저장을 현재 진행으로 교체할까요?", () => Save(slot));
        else Save(slot);
    }

    private void SelectLoad(int slot)
    {
        Confirm(slot, false, $"슬롯 {slot}을 불러올까요? 저장하지 않은 현재 진행은 사라집니다.", () => Load(slot));
    }

    private void Save(int slot)
    {
        var saves = GameSaveManager.Instance;
        if (saves == null) return;
        saves.SaveFromJournal(slot, journal);
        RefreshSlots();
        SetStatus(saves.Notice);
    }

    private void Load(int slot)
    {
        var saves = GameSaveManager.Instance;
        if (saves == null) return;
        if (saves.TryLoadFromJournal(slot, journal)) journal.Close();
        else
        {
            RefreshSlots();
            SetStatus(saves.Notice);
        }
    }

    private void Confirm(int slot, bool saving, string description, Action action)
    {
        if (IsConfirming) return;
        var row = slots[slot - 1];
        pendingSlot = row;
        confirmAction = action;
        SetStatus(description);
        foreach (var entry in slots)
        {
            entry.Save.interactable = false;
            entry.Load.interactable = false;
        }
        row.Save.gameObject.SetActive(false);
        row.Load.gameObject.SetActive(false);
        row.ConfirmLabel.text = saving ? "덮어쓰기" : "불러오기";
        var savePosition = ((RectTransform)row.Save.transform).anchoredPosition;
        var loadPosition = ((RectTransform)row.Load.transform).anchoredPosition;
        ((RectTransform)row.Cancel.transform).anchoredPosition = saving ? savePosition : loadPosition;
        ((RectTransform)row.Confirm.transform).anchoredPosition = saving ? loadPosition : savePosition;
        row.Cancel.navigation = new Navigation
        {
            mode = Navigation.Mode.Explicit,
            selectOnLeft = saving ? null : row.Confirm,
            selectOnRight = saving ? row.Confirm : null
        };
        row.Confirm.navigation = new Navigation
        {
            mode = Navigation.Mode.Explicit,
            selectOnLeft = saving ? row.Cancel : null,
            selectOnRight = saving ? null : row.Cancel
        };
        row.Cancel.gameObject.SetActive(true);
        row.Confirm.gameObject.SetActive(true);
        EventSystem.current?.SetSelectedGameObject(row.Cancel.gameObject);
    }

    private void SetStatus(string message)
    {
        status.text = message;
        status.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(message));
    }

    private void CloseOrCancel()
    {
        if (IsConfirming) CancelConfirmation();
        else journal.Close();
    }

    private void RunConfirmation()
    {
        var action = confirmAction;
        CancelConfirmation();
        action?.Invoke();
    }

    private Button MakeButton(RectTransform parent, string name, string caption, float x, float y, float width,
        float height, Action action)
    {
        var rect = Rect(parent, name, x, y, width, height);
        var image = rect.gameObject.AddComponent<Image>();
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(() => action());
        Label(rect, "Label", caption, 0, 0, width, height, 17, TavernUiTheme.Ink, TextAnchor.MiddleCenter);
        TavernUiTheme.SkinButton(button);
        return button;
    }

    private Text Label(RectTransform parent, string name, string caption, float x, float y, float width, float height,
        int fontSize, Color color, TextAnchor alignment = TextAnchor.MiddleLeft)
    {
        var label = Rect(parent, name, x, y, width, height).gameObject.AddComponent<Text>();
        label.font = font;
        label.fontSize = fontSize;
        label.text = caption;
        label.color = color;
        label.alignment = alignment;
        label.raycastTarget = false;
        return label;
    }

    private static RectTransform Wood(RectTransform parent, string name, float x, float y, float width, float height)
    {
        var rect = Rect(parent, name, x, y, width, height);
        TavernUiTheme.SkinDark(rect.gameObject.AddComponent<Image>());
        return rect;
    }

    private static RectTransform Rect(Transform parent, string name, float x, float y, float width, float height)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private sealed class SlotRow
    {
        internal Text Summary, Detail, ConfirmLabel;
        internal Button Save, Load, Cancel, Confirm;
    }
}
