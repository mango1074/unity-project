using UnityEngine;

/// 기존 스프라이트 머티리얼로 그리는 짧은 칼날 궤적/충격파. 텍스처 에셋 없이 생성한다.
public sealed class CombatSkillVfx : MonoBehaviour
{
    private LineRenderer line;
    private Vector2 direction;
    private float radius, elapsed;
    private bool ring;
    private float halfAngle;
    private const float Lifetime = 0.28f;
    private static Material material;

    public static void Play(Vector2 center, Vector2 direction, float radius, bool ring = false, float halfAngle = 70f)
    {
        var go = new GameObject(ring ? "Player slam wave" : "Player heavy slash");
        go.transform.position = center;
        var effect = go.AddComponent<CombatSkillVfx>();
        effect.direction = direction;
        effect.radius = radius;
        effect.ring = ring;
        effect.halfAngle = halfAngle * Mathf.Deg2Rad;
        effect.line = go.AddComponent<LineRenderer>();
        effect.line.sharedMaterial = Material;
        effect.line.useWorldSpace = false;
        effect.line.sortingOrder = 25;
        effect.line.numCapVertices = 3;
        effect.line.positionCount = 33;
        effect.Draw(0f);
    }

    internal static Material Material
    {
        get
        {
            if (material == null)
                material = new Material(Shader.Find("Sprites/Default")) { hideFlags = HideFlags.HideAndDontSave };
            return material;
        }
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        if (elapsed >= Lifetime) { Destroy(gameObject); return; }
        Draw(elapsed / Lifetime);
    }

    private void Draw(float t)
    {
        float facing = Mathf.Atan2(direction.y, direction.x);
        for (int i = 0; i < line.positionCount; i++)
        {
            float angle = facing + (ring ? Mathf.PI * 2f * i / 32f : Mathf.Lerp(-halfAngle, halfAngle, i / 32f));
            float r = radius * Mathf.Lerp(ring ? 0.2f : 0.75f, 1f, t);
            line.SetPosition(i, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle)) * r);
        }
        line.widthMultiplier = Mathf.Lerp(ring ? 0.16f : 0.3f, 0.02f, t);
        line.startColor = line.endColor = new Color(1f, ring ? 0.58f : 0.9f, ring ? 0.22f : 0.65f, 1f - t);
    }
}
