using UnityEngine;

/// 손님 머리 위에 주문한 요리를 보여주는 말풍선입니다.
/// 씬이나 프리팹에서 따로 만들지 않아도 실행할 때 스스로 만듭니다.
[DisallowMultipleComponent]
public class CustomerOrderBubble : MonoBehaviour
{
    [Header("배치")]
    [Tooltip("손님 기준으로 말풍선이 뜨는 위치입니다.")]
    [SerializeField] private Vector2 offset = new Vector2(0f, 1.4f);
    [Min(0.05f)]
    [SerializeField] private float iconSize = 1f;

    [Header("그림")]
    [Tooltip("비워 두면 요리 아이콘만 표시합니다.")]
    [SerializeField] private Sprite backgroundSprite;
    [SerializeField] private Color backgroundColor = new Color(1f, 1f, 1f, 0.9f);
    [Min(1f)]
    [SerializeField] private float backgroundScale = 1.5f;
    [Tooltip("손님 그림보다 얼마나 앞에 그릴지 정합니다.")]
    [SerializeField] private int sortingOrderOffset = 10;

    [Header("연출")]
    [Min(0f)]
    [SerializeField] private float popDuration = 0.18f;
    [Min(0f)]
    [SerializeField] private float rejectFlashDuration = 0.45f;
    [SerializeField] private Color rejectColor = new Color(1f, 0.35f, 0.35f);

    private Transform bubbleRoot;
    private SpriteRenderer backgroundRenderer;
    private SpriteRenderer iconRenderer;
    private float popTimer;
    private float rejectTimer;

    public bool IsVisible => bubbleRoot != null && bubbleRoot.gameObject.activeSelf;

    /// 주문한 요리 아이콘을 띄웁니다. 아이콘이 없으면 말풍선을 숨깁니다.
    public void Show(Sprite icon)
    {
        if (icon == null)
        {
            Hide();
            return;
        }

        EnsureBuilt();

        iconRenderer.sprite = icon;
        iconRenderer.transform.localScale = CalculateIconScale(icon);
        bubbleRoot.gameObject.SetActive(true);

        popTimer = popDuration;
        rejectTimer = 0f;
        ApplyColors(0f);
        ApplyPopScale();
    }

    public void Hide()
    {
        if (bubbleRoot == null)
        {
            return;
        }

        bubbleRoot.gameObject.SetActive(false);
        popTimer = 0f;
        rejectTimer = 0f;
    }

    /// 주문과 다른 음식을 건넸을 때 말풍선을 빨갛게 깜빡입니다.
    public void PlayRejectFeedback()
    {
        if (!IsVisible)
        {
            return;
        }

        rejectTimer = rejectFlashDuration;
    }

    private void LateUpdate()
    {
        if (!IsVisible)
        {
            return;
        }

        if (popTimer > 0f)
        {
            popTimer = Mathf.Max(0f, popTimer - Time.deltaTime);
            ApplyPopScale();
        }

        if (rejectTimer > 0f)
        {
            rejectTimer = Mathf.Max(0f, rejectTimer - Time.deltaTime);
            ApplyColors(rejectFlashDuration > 0f ? rejectTimer / rejectFlashDuration : 0f);
        }
    }

    private void EnsureBuilt()
    {
        if (bubbleRoot != null)
        {
            return;
        }

        SpriteRenderer ownerRenderer = GetComponent<SpriteRenderer>();

        GameObject rootObject = new GameObject("OrderBubble");
        bubbleRoot = rootObject.transform;
        bubbleRoot.SetParent(transform, false);
        bubbleRoot.localPosition = offset;

        if (backgroundSprite != null)
        {
            backgroundRenderer = CreateRenderer("Background", ownerRenderer, 0);
            backgroundRenderer.sprite = backgroundSprite;
            backgroundRenderer.transform.localScale = CalculateIconScale(backgroundSprite) * backgroundScale;
        }

        iconRenderer = CreateRenderer("Icon", ownerRenderer, 1);
    }

    private SpriteRenderer CreateRenderer(string rendererName, SpriteRenderer ownerRenderer, int extraOrder)
    {
        GameObject rendererObject = new GameObject(rendererName);
        rendererObject.transform.SetParent(bubbleRoot, false);

        SpriteRenderer renderer = rendererObject.AddComponent<SpriteRenderer>();

        if (ownerRenderer != null)
        {
            renderer.sortingLayerID = ownerRenderer.sortingLayerID;
            renderer.sortingOrder = ownerRenderer.sortingOrder + sortingOrderOffset + extraOrder;
        }
        else
        {
            renderer.sortingOrder = sortingOrderOffset + extraOrder;
        }

        return renderer;
    }

    /// 아이콘 그림의 원래 크기와 상관없이 항상 같은 크기로 보이게 맞춥니다.
    private Vector3 CalculateIconScale(Sprite sprite)
    {
        if (sprite == null)
        {
            return Vector3.one;
        }

        Vector2 spriteSize = sprite.bounds.size;
        float largestSide = Mathf.Max(spriteSize.x, spriteSize.y);

        if (largestSide <= 0f)
        {
            return Vector3.one;
        }

        float scale = iconSize / largestSide;
        return new Vector3(scale, scale, 1f);
    }

    private void ApplyPopScale()
    {
        float progress = popDuration > 0f ? 1f - (popTimer / popDuration) : 1f;
        float scale = Mathf.Lerp(0.6f, 1f, Mathf.SmoothStep(0f, 1f, progress));
        bubbleRoot.localScale = new Vector3(scale, scale, 1f);
    }

    /// flashStrength가 1이면 완전히 빨갛고 0이면 원래 색입니다.
    private void ApplyColors(float flashStrength)
    {
        if (iconRenderer != null)
        {
            iconRenderer.color = Color.Lerp(Color.white, rejectColor, flashStrength);
        }

        if (backgroundRenderer != null)
        {
            backgroundRenderer.color = Color.Lerp(backgroundColor, rejectColor, flashStrength);
        }
    }

    private void OnDisable()
    {
        Hide();
    }
}
