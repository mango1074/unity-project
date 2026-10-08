using UnityEngine;

/// 손님이 얼마나 더 기다려 줄지 보여주는 막대입니다.
/// 말풍선과 마찬가지로 씬이나 프리팹에 없어도 실행할 때 스스로 만듭니다.
[DisallowMultipleComponent]
public class CustomerPatienceBar : MonoBehaviour
{
    [Header("배치")]
    [Tooltip("손님 기준으로 막대가 뜨는 위치입니다. 주문 말풍선 바로 아래를 기본값으로 합니다.")]
    [SerializeField] private Vector2 offset = new Vector2(0f, 0.8f);
    [SerializeField] private Vector2 barSize = new Vector2(0.9f, 0.12f);
    [Tooltip("막대 테두리(배경이 보이는) 두께입니다.")]
    [Min(0f)]
    [SerializeField] private float borderThickness = 0.025f;

    [Header("색")]
    [SerializeField] private Color backgroundColor = new Color(0.12f, 0.12f, 0.14f, 0.85f);
    [Tooltip("시간이 넉넉할 때의 색입니다.")]
    [SerializeField] private Color fullColor = new Color(0.35f, 0.82f, 0.38f);
    [Tooltip("절반쯤 지났을 때의 색입니다.")]
    [SerializeField] private Color middleColor = new Color(0.95f, 0.83f, 0.3f);
    [Tooltip("거의 다 기다렸을 때의 색입니다.")]
    [SerializeField] private Color emptyColor = new Color(0.9f, 0.3f, 0.3f);
    [Tooltip("손님 그림보다 얼마나 앞에 그릴지 정합니다.")]
    [SerializeField] private int sortingOrderOffset = 10;

    private Transform barRoot;
    private SpriteRenderer backgroundRenderer;
    private SpriteRenderer fillRenderer;
    private static Sprite solidSprite;

    public bool IsVisible => barRoot != null && barRoot.gameObject.activeSelf;

    /// 남은 인내심을 0~1로 표시합니다. 1이면 가득 찬 상태입니다.
    public void SetRatio(float ratio)
    {
        EnsureBuilt();

        ratio = Mathf.Clamp01(ratio);
        barRoot.gameObject.SetActive(true);

        Vector2 fillSize = GetFillSize();
        fillRenderer.transform.localScale = new Vector3(fillSize.x * ratio, fillSize.y, 1f);

        // 가운데 기준 그림이므로 왼쪽에서부터 줄어들도록 위치도 함께 옮깁니다.
        fillRenderer.transform.localPosition = new Vector3(-fillSize.x * (1f - ratio) * 0.5f, 0f, 0f);
        fillRenderer.color = GetFillColor(ratio);
    }

    public void Hide()
    {
        if (barRoot == null)
        {
            return;
        }

        barRoot.gameObject.SetActive(false);
    }

    private Vector2 GetFillSize()
    {
        return new Vector2(
            Mathf.Max(0.01f, barSize.x - borderThickness * 2f),
            Mathf.Max(0.01f, barSize.y - borderThickness * 2f));
    }

    /// 넉넉함(초록) -> 절반(노랑) -> 임박(빨강) 으로 이어서 바뀝니다.
    private Color GetFillColor(float ratio)
    {
        return EvaluateColor(ratio, fullColor, middleColor, emptyColor);
    }

    /// 주문 목록 HUD도 같은 색 변화를 쓰도록 공개해 둡니다.
    public static Color EvaluateColor(float ratio, Color full, Color middle, Color empty)
    {
        if (ratio > 0.5f)
        {
            return Color.Lerp(middle, full, (ratio - 0.5f) * 2f);
        }

        return Color.Lerp(empty, middle, ratio * 2f);
    }

    private void EnsureBuilt()
    {
        if (barRoot != null)
        {
            return;
        }

        SpriteRenderer ownerRenderer = GetComponent<SpriteRenderer>();

        GameObject rootObject = new GameObject("PatienceBar");
        barRoot = rootObject.transform;
        barRoot.SetParent(transform, false);
        barRoot.localPosition = offset;

        backgroundRenderer = CreateRenderer("Background", ownerRenderer, 0);
        backgroundRenderer.color = backgroundColor;
        backgroundRenderer.transform.localScale = new Vector3(barSize.x, barSize.y, 1f);

        fillRenderer = CreateRenderer("Fill", ownerRenderer, 1);
    }

    private SpriteRenderer CreateRenderer(string rendererName, SpriteRenderer ownerRenderer, int extraOrder)
    {
        GameObject rendererObject = new GameObject(rendererName);
        rendererObject.transform.SetParent(barRoot, false);

        SpriteRenderer renderer = rendererObject.AddComponent<SpriteRenderer>();
        renderer.sprite = GetSolidSprite();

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

    /// 별도 그림 파일 없이 쓰도록 1x1 흰색 그림을 한 번만 만들어 함께 씁니다.
    /// Pixels Per Unit을 1로 두었기 때문에 localScale이 그대로 월드 크기가 됩니다.
    private static Sprite GetSolidSprite()
    {
        if (solidSprite != null)
        {
            return solidSprite;
        }

        Texture2D texture = new Texture2D(1, 1);
        texture.SetPixel(0, 0, Color.white);
        texture.Apply();

        solidSprite = Sprite.Create(texture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
        solidSprite.name = "CustomerPatienceBarSolid";
        return solidSprite;
    }

    private void OnDisable()
    {
        Hide();
    }
}
