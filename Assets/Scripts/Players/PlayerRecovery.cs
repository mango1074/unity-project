using System.Collections;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerHealth))]
public sealed class PlayerRecovery : MonoBehaviour
{
    [SerializeField] private Transform returnPoint;
    private PlayerHealth health;
    private bool waitingForRespawn;
    private bool ownsPause;
    private float resumeTimeScale;
    private Vector3 initialPosition;
    private GameObject deathWindow;
    internal bool WaitingForRespawn => waitingForRespawn;

    private void Awake()
    {
        health = GetComponent<PlayerHealth>();
        initialPosition = transform.position;
        health.Died += BeginRecovery;
    }

    private void OnDestroy()
    {
        if (health != null) health.Died -= BeginRecovery;
        ReleasePause();
        if (deathWindow != null) Destroy(deathWindow);
    }

    private void BeginRecovery()
    {
        if (waitingForRespawn) return;
        waitingForRespawn = true;
        StartCoroutine(ShowDeath());
    }

    private IEnumerator ShowDeath()
    {
        // 피격 콜백이 끝난 뒤 장비 보너스와 소지품을 정리한다.
        yield return null;
        if (StorageChestUI.Instance?.IsOpen == true) StorageChestUI.Instance.Close();
        if (NpcDialogueUI.Instance?.IsOpen == true) NpcDialogueUI.Instance.Close();
        FindAnyObjectByType<JournalMenu>()?.Close();
        FindAnyObjectByType<InventoryManager>()?.DropAllOnDeath(transform.position);
        resumeTimeScale = Time.timeScale > 0 ? Time.timeScale : 1;
        ownsPause = true;
        Time.timeScale = 0;
        if (Manager.Instance != null) Manager.Instance.isInteracting = true;
        if (deathWindow == null) BuildDeathWindow();
        deathWindow.SetActive(true);
    }

    private void LateUpdate()
    {
        if (!ownsPause) return;
        Time.timeScale = 0;
        if (Manager.Instance != null) Manager.Instance.isInteracting = true;
    }

    public void Respawn()
    {
        if (!waitingForRespawn || !ownsPause) return;
        waitingForRespawn = false;
        deathWindow.SetActive(false);
        FindAnyObjectByType<Boss2Encounter>()?.ResetForDeparture();
        CLickTeleport.MoveTraveler(transform, returnPoint != null ? returnPoint.position : initialPosition);
        health.Revive();
        ReleasePause();
        GameSaveManager.Instance?.SetNotice("가게 앞에서 다시 태어났어요. 떨어뜨린 아이템은 사망한 곳에서 회수할 수 있어요.");
    }

    private void ReleasePause()
    {
        if (!ownsPause) return;
        ownsPause = false;
        Time.timeScale = resumeTimeScale;
        if (Manager.Instance != null) Manager.Instance.isInteracting = false;
    }

    private void BuildDeathWindow()
    {
        deathWindow = new GameObject("PlayerDeathWindow", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = deathWindow.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 2000;
        canvas.pixelPerfect = true;
        var scaler = deathWindow.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        scaler.scaleFactor = Mathf.Max(1, Mathf.Floor(Screen.height / 800f));
        var shade = new GameObject("Shade", typeof(Image)).GetComponent<Image>();
        shade.transform.SetParent(deathWindow.transform, false);
        shade.rectTransform.anchorMin = Vector2.zero;
        shade.rectTransform.anchorMax = Vector2.one;
        shade.rectTransform.offsetMin = shade.rectTransform.offsetMax = Vector2.zero;
        shade.color = new Color(0.04f, 0.02f, 0.03f, 0.85f);
        var frame = new GameObject("Card", typeof(Image)).GetComponent<Image>();
        frame.transform.SetParent(shade.transform, false);
        frame.rectTransform.sizeDelta = new Vector2(580, 300);
        TavernUiTheme.SkinDark(frame);
        var title = DeathLabel(frame.transform, "쓰러졌어요", 32, 92, new Vector2(540, 50));
        title.color = TavernUiTheme.Gold;
        DeathLabel(frame.transform, "돈은 그대로 유지됩니다.\n가방·손에 든 아이템·착용 장비는\n사망한 곳에 떨어져 있어요.", 22, 8, new Vector2(540, 110));
        var buttonImage = new GameObject("Respawn", typeof(Image), typeof(Button)).GetComponent<Image>();
        buttonImage.transform.SetParent(frame.transform, false);
        buttonImage.rectTransform.anchoredPosition = new Vector2(0, -96);
        buttonImage.rectTransform.sizeDelta = new Vector2(310, 52);
        var button = buttonImage.GetComponent<Button>();
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(Respawn);
        DeathLabel(button.transform, "다시 태어나기", 22, 0, new Vector2(310, 52));
        TavernUiTheme.SkinButton(button);
    }

    private static Text DeathLabel(Transform parent, string value, int size, float y, Vector2 dimensions)
    {
        var text = new GameObject("Text", typeof(Text)).GetComponent<Text>();
        text.transform.SetParent(parent, false);
        text.rectTransform.anchoredPosition = new Vector2(0, y);
        text.rectTransform.sizeDelta = dimensions;
        text.font = GameFonts.Regular;
        text.fontSize = size;
        text.text = value;
        text.color = TavernUiTheme.Cream;
        text.alignment = TextAnchor.MiddleCenter;
        text.raycastTarget = false;
        return text;
    }
}
