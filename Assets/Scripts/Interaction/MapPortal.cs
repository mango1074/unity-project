using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Collider2D))]
[DisallowMultipleComponent]
public class MapPortal : MonoBehaviour
{
    [Header("연결")]
    [SerializeField] private MapPortal destination;
    [Tooltip("여기로 도착할 때 화면에 표시됩니다.")]
    [SerializeField] private string areaName = "채집터";
    [Tooltip("포털 영역 밖이어야 합니다.")]
    [SerializeField] private Vector2 arrivalOffset = new Vector2(0f, -1.5f);

    [Header("연출")]
    [Min(0f)]
    [SerializeField] private float fadeSeconds = 0.3f;
    [Min(0f)]
    [SerializeField] private float holdSeconds = 0.35f;
    [SerializeField] private string playerTag = "Player";

    private static bool isTraveling;
    private static CanvasGroup fadeGroup;
    private static TextMeshProUGUI fadeLabel;

    private float ignoreUntil;

    public MapPortal Destination => destination;
    public string AreaName => areaName;
    public Vector2 ArrivalPoint => (Vector2)transform.position + arrivalOffset;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (isTraveling || Time.time < ignoreUntil || other.isTrigger || !other.CompareTag(playerTag))
        {
            return;
        }

        if (destination == null)
        {
            Debug.LogWarning("[MapPortal] 도착 포털이 연결되지 않았습니다.", this);
            return;
        }

        Rigidbody2D body = other.attachedRigidbody;
        StartCoroutine(Travel(body != null ? body.transform : other.transform, body));
    }

    private IEnumerator Travel(Transform player, Rigidbody2D body)
    {
        isTraveling = true;
        Manager manager = Manager.Instance;
        bool previousInteracting = manager != null && manager.isInteracting;
        if (manager != null)
        {
            manager.isInteracting = true;
        }

        if (body != null)
        {
            body.linearVelocity = Vector2.zero;
        }

        EnsureFadeOverlay();
        Sfx.Play(SfxId.Portal);
        fadeLabel.text = destination.areaName;
        yield return Fade(0f, 1f);

        Vector2 from = player.position;
        Vector2 to = destination.ArrivalPoint;
        if (body != null)
        {
            body.position = to;
        }
        player.position = new Vector3(to.x, to.y, player.position.z);
        Physics2D.SyncTransforms();

        // CameraFollow가 천천히 따라오지 않게 같이 옮긴다.
        Camera mainCamera = Camera.main;
        if (mainCamera != null)
        {
            mainCamera.transform.position += (Vector3)(to - from);
        }

        destination.ignoreUntil = Time.time + 0.5f;
        yield return new WaitForSecondsRealtime(holdSeconds);
        yield return Fade(1f, 0f);

        if (manager != null)
        {
            manager.isInteracting = previousInteracting;
        }
        isTraveling = false;
    }

    private IEnumerator Fade(float from, float to)
    {
        fadeGroup.gameObject.SetActive(true);
        float elapsed = 0f;
        while (elapsed < fadeSeconds)
        {
            elapsed += Time.unscaledDeltaTime;
            fadeGroup.alpha = Mathf.Lerp(from, to, elapsed / fadeSeconds);
            yield return null;
        }

        fadeGroup.alpha = to;
        fadeGroup.blocksRaycasts = to > 0f;
        if (to <= 0f)
        {
            fadeGroup.gameObject.SetActive(false);
        }
    }

    private void OnDisable()
    {
        if (!isTraveling)
        {
            return;
        }

        isTraveling = false;
        if (Manager.Instance != null)
        {
            Manager.Instance.isInteracting = false;
        }
        if (fadeGroup != null)
        {
            fadeGroup.alpha = 0f;
            fadeGroup.gameObject.SetActive(false);
        }
    }

    private static void EnsureFadeOverlay()
    {
        if (fadeGroup != null)
        {
            return;
        }

        var canvasObject = new GameObject("MapPortalFade", typeof(Canvas), typeof(CanvasGroup));
        DontDestroyOnLoad(canvasObject);
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 900;
        fadeGroup = canvasObject.GetComponent<CanvasGroup>();
        fadeGroup.alpha = 0f;

        var background = new GameObject("Background", typeof(RectTransform), typeof(Image));
        background.transform.SetParent(canvasObject.transform, false);
        Stretch(background.GetComponent<RectTransform>());
        background.GetComponent<Image>().color = Color.black;

        var label = new GameObject("AreaName", typeof(RectTransform), typeof(TextMeshProUGUI));
        label.transform.SetParent(canvasObject.transform, false);
        Stretch(label.GetComponent<RectTransform>());
        fadeLabel = label.GetComponent<TextMeshProUGUI>();
        TMP_FontAsset font = DailyReportLayoutBuilder.FindFont();
        if (font != null)
        {
            fadeLabel.font = font;
        }
        fadeLabel.fontSize = 42f;
        fadeLabel.alignment = TextAlignmentOptions.Center;
        fadeLabel.color = new Color(1f, 0.93f, 0.75f);
        fadeLabel.raycastTarget = false;

        canvasObject.SetActive(false);
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private void Reset()
    {
        GetComponent<Collider2D>().isTrigger = true;
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.4f, 0.8f, 1f, 0.9f);
        Gizmos.DrawWireSphere(ArrivalPoint, 0.25f);
        if (destination != null)
        {
            Gizmos.color = new Color(0.4f, 0.8f, 1f, 0.35f);
            Gizmos.DrawLine(transform.position, destination.transform.position);
        }
    }
}
