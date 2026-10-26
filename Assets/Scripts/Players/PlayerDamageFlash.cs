using UnityEngine;

/// 체력 계산과 독립적인 피격 시각효과. 음식/아이템 렌더러는 변경하지 않는다.
[DisallowMultipleComponent, RequireComponent(typeof(PlayerHealth))]
[DefaultExecutionOrder(1000)]
public class PlayerDamageFlash : MonoBehaviour
{
    [Tooltip("플레이어 몸체 렌더러만 지정하세요. 비워두면 루트 렌더러를 사용합니다.")]
    [SerializeField] private SpriteRenderer[] bodyRenderers;
    [SerializeField] private Color flashColor = new Color(1f, 0.15f, 0.15f, 1f);
    [SerializeField, Min(0.01f)] private float duration = 0.35f;
    private PlayerHealth health;
    private Color[] originalColors;
    private float elapsed;
    private bool flashing;

    private void Awake()
    {
        health = GetComponent<PlayerHealth>();
        if (bodyRenderers == null || bodyRenderers.Length == 0)
        {
            SpriteRenderer body = GetComponent<SpriteRenderer>();
            if (body == null) body = GetComponentInChildren<SpriteRenderer>(true);
            bodyRenderers = body != null ? new[] { body } : new SpriteRenderer[0];
        }
        originalColors = new Color[bodyRenderers.Length];
        for (int i = 0; i < bodyRenderers.Length; i++)
            if (bodyRenderers[i] != null) originalColors[i] = bodyRenderers[i].color;
    }

    private void OnEnable() => health.Damaged += OnDamaged;

    private void OnDamaged(float damage)
    {
        if (damage <= 0f) return;
        elapsed = 0f; // 연속 피격은 원래 색을 다시 저장하지 않고 효과만 재시작한다.
        flashing = true;
        ApplyColor(0f);
    }

    private void LateUpdate()
    {
        if (!flashing) return;
        elapsed += Time.deltaTime;
        float progress = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, duration));
        ApplyColor(progress);
        if (progress >= 1f) flashing = false;
    }

    private void ApplyColor(float progress)
    {
        for (int i = 0; i < bodyRenderers.Length; i++)
        {
            if (bodyRenderers[i] == null) continue;
            Color red = flashColor;
            red.a = originalColors[i].a;
            bodyRenderers[i].color = Color.Lerp(red, originalColors[i], progress);
        }
    }

    private void OnDisable()
    {
        if (health != null) health.Damaged -= OnDamaged;
        flashing = false;
        if (originalColors != null) ApplyColor(1f);
    }
}
