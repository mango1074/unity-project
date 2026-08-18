using UnityEngine;
using TMPro;

public class DamagePopup : MonoBehaviour
{
    private float moveSpeed = 1.2f;
    private float lifeTime = 1f;
    private float fadeStartTime = 0.4f; // 이 시점부터 페이드 시작

    // Pop Animation
    private float popScale = 2f;
    private float popDuration = 0.1f;
    private Color critColor = new Color(1f, 0.45f, 0.15f);

    // spawn offset
    private Vector3 spawnOffset = new Vector3(0f, -0.2f, 0f);
    private float randomOffsetRange = 0.25f;
    [SerializeField] private int sortingOrder = 100;
    
    private TextMeshPro text;
    private Color baseColor;
    private float timer;
    private float popTimer;
    private bool isPopping = true;
    void Awake()
    {
        text = GetComponent<TextMeshPro>();
        text.sortingOrder = sortingOrder;
    }

    public void Setup(float damage, bool isCrit, Transform spawnTransform)
    {
        text.text = Mathf.RoundToInt(damage).ToString();
        baseColor = isCrit ? critColor : Color.white;
        text.color = baseColor;

        timer = lifeTime;
        popTimer = 0f;
        isPopping = true;

        // 팝업은 몬스터의 자식이 아니라 월드 풀 아래에서 관리한다.
        // 따라서 몬스터가 비활성화되어도 이 위치와 애니메이션이 유지된다.
        transform.SetParent(Manager.Instance.pool.transform, false);
        Vector3 randomOffset = new Vector3(
            Random.Range(-randomOffsetRange, randomOffsetRange),
            Random.Range(-0.1f, 0.1f),
            0f
        );
        transform.position = spawnTransform.position + spawnOffset + randomOffset;
        transform.localScale = Vector3.zero;
    }

    void Update()
    {
        // 등장 팝 애니메이션
        if (isPopping)
        {
            popTimer += Time.deltaTime;
            float t = popTimer / popDuration;
            float scale = Mathf.Lerp(0f, popScale, t);
            transform.localScale = Vector3.one * scale;

            if (t >= 1f)
                isPopping = false;

            return;
        }

        // 위로 떠오르기
        transform.position += Vector3.up * moveSpeed * Time.deltaTime;

        timer -= Time.deltaTime;

        if (timer < fadeStartTime)
        {
            float alpha = Mathf.Clamp01(timer / fadeStartTime);
            baseColor.a = alpha;
            text.color = baseColor;
        }

        if (timer <= 0f)
        {
            gameObject.SetActive(false);
        }
    }
}
