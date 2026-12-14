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

    private PlayerController controller;
    private Rigidbody2D body;
    private PlayerFoodHolder returnHolder;
    private TownReturnStone returnStone;
    private ReturnStoneCircle returnCircle;
    private float returnDuration;
    private Vector2 returnOrigin;
    private float returnAt;
    private int lastSeconds;
    private string returnNotice;
    private float noticeUntil;
    internal string ReturnNotice => returnStone != null || Time.unscaledTime < noticeUntil ? returnNotice : null;

    private void Awake()
    {
        health = GetComponent<PlayerHealth>();
        controller = GetComponent<PlayerController>();
        body = GetComponent<Rigidbody2D>();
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
        // 이동 입력과 피격 판정이 반영된 뒤, 마지막 프레임까지 취소 조건을 먼저 확인한다.
        if (returnStone != null) UpdateReturn();
        if (!ownsPause) return;
        Time.timeScale = 0;
        if (Manager.Instance != null) Manager.Instance.isInteracting = true;
    }

    private Vector2 ReturnPosition => body != null ? body.position : (Vector2)transform.position;

    internal bool TryBeginReturn(PlayerFoodHolder holder)
    {
        if (!isActiveAndEnabled || returnStone != null || waitingForRespawn || health.IsDead ||
            holder == null || !(holder.HeldItem is TownReturnStone stone)) return false;
        if (returnPoint == null)
        {
            ShowReturnNotice("마을 귀환 지점을 찾지 못했어요.");
            return false;
        }

        returnHolder = holder;
        returnStone = stone;
        returnOrigin = ReturnPosition;
        returnDuration = Mathf.Max(0.1f, stone.channelSeconds);
        returnAt = Time.time + returnDuration;
        if (returnCircle == null) returnCircle = ReturnStoneCircle.Create(transform);
        returnCircle.gameObject.SetActive(true);
        lastSeconds = 0;
        health.Damaged += InterruptOnDamage;
        return true;
    }

    private void InterruptOnDamage(float damage) => EndReturn("피해를 받아 귀환이 취소됐어요.");

    private void UpdateReturn()
    {
        if (returnHolder == null || returnHolder.HeldItem != returnStone || health.IsDead || returnPoint == null)
        {
            EndReturn("귀환이 취소됐어요.");
            return;
        }
        // 물리 좌표로 비교해 보간에 의한 흔들림은 무시하고 강제 이동도 감지한다.
        if ((controller != null && controller.HasMoveInput) || (ReturnPosition - returnOrigin).sqrMagnitude > 0.0001f ||
            (Manager.Instance != null && Manager.Instance.isKnifeStuck))
        {
            EndReturn("이동해서 귀환이 취소됐어요.");
            return;
        }
        if (Time.timeScale <= 0f) return;
        if (!CLickTeleport.CanTravel() || NpcServicePause.BlocksWorldInput)
        {
            EndReturn("귀환이 취소됐어요.");
            return;
        }

        int seconds = Mathf.CeilToInt(returnAt - Time.time);
        if (seconds > 0)
        {
            var feet = controller != null ? controller.VisualFootPosition : transform.position;
            float remaining = returnAt - Time.time;
            returnCircle.Draw(feet, returnDuration - remaining, 1f - remaining / returnDuration);
            if (seconds != lastSeconds)
            {
                lastSeconds = seconds;
                returnNotice = $"귀환 정신집중 · {seconds}초\n이동하거나 피해를 받으면 취소됩니다.";
            }
            return;
        }

        EndReturn("귀환석으로 가게 앞에 돌아왔어요.");
        // 이동 후 동굴에 남아 있던 칼이 벽에 꽂혀 플레이어를 다시 끌어가지 않게 한다.
        GetComponentInChildren<KnifeShoot>()?.CancelAim();
        var pools = Manager.Instance?.pool?.pools;
        if (pools != null && pools.Length > 0)
            foreach (var obj in pools[0])
                if (obj != null && obj.activeSelf) obj.GetComponent<Knife>()?.KnifeCollect();
        CLickTeleport.MoveTraveler(transform, returnPoint.position);
        GameSaveManager.Instance?.SetNotice(returnNotice);
    }

    private void ShowReturnNotice(string message)
    {
        returnNotice = message;
        noticeUntil = Time.unscaledTime + 1.5f;
    }

    private void EndReturn(string message)
    {
        if (health != null) health.Damaged -= InterruptOnDamage;
        if (returnCircle != null) returnCircle.gameObject.SetActive(false);
        returnStone = null;
        returnHolder = null;
        ShowReturnNotice(message);
    }

    private void OnDisable() => EndReturn(null);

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
        DeathLabel(frame.transform, "돈과 착용 중인 장비는 유지됩니다.\n가방과 손에 든 아이템은\n쓰러진 곳에서 찾을 수 있어요.", 22, 8, new Vector2(540, 110));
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
