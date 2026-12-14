using UnityEngine;
using UnityEngine.UI;

public partial class StoreManagementUI
{
    private Button staffTab, hireStaff, dismissStaff, retrieveStaffDish, payWages;
    private GameObject staffPanel;
    private Text staffTitle, delegatedDuties, wageFooter;
    private readonly Text[] rosterLabels = new Text[StoreStaff.MaximumEmployees];
    private readonly Image[] rosterIcons = new Image[StoreStaff.MaximumEmployees];

    private void BuildStaffPage(RectTransform host, Font font)
    {
        staffTab = StoreEditorControls.Button(host, "StaffTab", "직원 고용", font, 404, 161, 170, 36, () => ShowPage(false, true));
        var page = StoreEditorControls.Rect(host, "StaffPage", 40, 208, 740, 336);
        staffPanel = page.gameObject;
        var paper = page.gameObject.AddComponent<Image>();
        TavernUiTheme.SkinLedgerPaper(paper);

        staffTitle = StoreEditorControls.Label(page, "RosterSummary", "", font, 22, 13, 695, 38, 25, TavernUiTheme.Ink);
        delegatedDuties = StoreEditorControls.Label(page, "Duties", "", font, 22, 54, 695, 43, 17, TavernUiTheme.Ink);

        var uniformNames = new[] { "Linen", "Saffron", "Berry" };
        for (int i = 0; i < rosterLabels.Length; i++)
        {
            var row = StoreEditorControls.Rect(page, "EmployeeSlot" + (i + 1), 22 + i * 236, 105, 222, 100);
            TavernUiTheme.SkinSolidInset(row.gameObject.AddComponent<Image>(), TavernUiTheme.SlotPaper);
            var icon = StoreEditorControls.Rect(row, "Portrait", 14, 24, 49, 49).gameObject.AddComponent<Image>();
            icon.sprite = Resources.Load<Sprite>("TavernUI/Staff/" + uniformNames[i]);
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            rosterIcons[i] = icon;
            rosterLabels[i] = StoreEditorControls.Label(row, "EmployeeStatus", "", font, 73, 12, 139, 77, 16, TavernUiTheme.Ink);
        }

        wageFooter = StoreEditorControls.Label(page, "Wages", "", font, 22, 215, 695, 41, 17, TavernUiTheme.Ink);
        hireStaff = StoreEditorControls.Button(page, "Hire", "홀 직원 고용", font, 22, 266, 165, 44, () => ChangeStaffRoster(true));
        dismissStaff = StoreEditorControls.Button(page, "Dismiss", "한 명 계약 종료", font, 199, 266, 165, 44, () => ChangeStaffRoster(false));
        payWages = StoreEditorControls.Button(page, "PayWages", "미지급 급여 지급", font, 376, 266, 165, 44, PayStaffWages);
        retrieveStaffDish = StoreEditorControls.Button(page, "Retrieve", "전달대 접시 회수", font, 553, 266, 165, 44, RetrieveStaffDish);
    }

    private void ChangeStaffRoster(bool hire)
    {
        var staff = StoreManager.Instance?.Staff;
        if (staff == null) return;
        string message;
        if (hire) staff.TryHire(out message);
        else staff.TryDismiss(out message);
        SetStatus(message);
        RefreshStaffPage();
    }

    private void PayStaffWages()
    {
        var staff = StoreManager.Instance?.Staff;
        if (staff == null) return;
        staff.TryPayOverdue(out string message);
        SetStatus(message);
        RefreshStaffPage();
    }

    private void RetrieveStaffDish()
    {
        var staff = StoreManager.Instance?.Staff;
        SetStatus(staff?.TryRecoverDish() == true ? "전달대 접시를 가방에 넣었어요." : "직원이 운반 중이거나 가방에 공간이 없어요.");
        RefreshStaffPage();
    }

    private void RefreshStaffPage()
    {
        if (staffPanel?.activeSelf != true || StoreManager.Instance?.Staff is not StoreStaff staff) return;
        int count = staff.Employees;
        int limit = staff.Capacity;
        staffTitle.text = $"홀 직원  {count}/{limit}명";
        delegatedDuties.text = staff.ServingUnlocked
            ? "손님 안내 · 자리 정리 · 전달대에 올린 완성 요리를 가장 오래 기다린 주문부터 서빙"
            : "손님 안내 · 식사 후 자리 정리   /   전달대 서빙은 인기 식당에서 해금";
        for (int i = 0; i < rosterLabels.Length; i++)
        {
            string rank = DailyReportManager.Instance?.RankTitle(i + 1) ?? "";
            rosterLabels[i].text = i < count ? $"홀 직원 {i + 1}\n고용 중" :
                i < limit ? "고용 가능" : rank + "\n랭크에서 해금";
            rosterIcons[i].color = i < count ? Color.white : new Color32(130, 113, 95, 145);
        }
        wageFooter.text = $"추가 순서별 350 / 500 / 650원   ·   예상 급여 {staff.ScheduledWages:N0}원 · 마감 정산에서 차감";
        if (staff.TrialAvailable && limit > 0)
            wageFooter.text = $"첫 근무일 1명 무료 · 예상 {staff.ScheduledWages:N0}원 · 첫 직원 급여 350원 면제";
        if (staff.UnpaidWages > 0)
            wageFooter.text = $"미지급 급여 {staff.UnpaidWages:N0}원 · 영업 전에 지급하면 다음 근무부터 복귀";
        payWages.gameObject.SetActive(staff.UnpaidWages > 0);
        payWages.interactable = staff.CanEditRoster;
        payWages.GetComponentInChildren<Text>().text = $"급여 지급 {staff.UnpaidWages:N0}원";
        hireStaff.interactable = staff.CanHire;
        dismissStaff.interactable = staff.CanDismiss;
        retrieveStaffDish.gameObject.SetActive(staff.Counter?.HasItem() == true);
    }
}
