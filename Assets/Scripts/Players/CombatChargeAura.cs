using UnityEngine;

/// 발밑 원은 충전 진행을, 몸 주변 오라는 충전 완료를 표시한다.
[DisallowMultipleComponent]
public sealed class CombatChargeAura : MonoBehaviour
{
    public enum AuraKind { None, Melee, Throw }
    public AuraKind ActiveKind { get; private set; }
    public bool ReadyIndicatorVisible => readyRing != null && readyRing.IsVisible;
    public bool MeleeIndicatorVisible => meleeRing != null && meleeRing.IsVisible;
    private PlayerAttack attack;
    private KnifeShoot shooter;
    private SpriteRenderer body;
    private PlayerController controller;
    private CombatChargeRing readyRing, meleeRing;
    private Transform visual;
    private LineRenderer halo, core;
    private readonly LineRenderer[] wisps = new LineRenderer[3];
    private readonly LineRenderer[] sparks = new LineRenderer[5];
    private float readyAt;

    private void Start()
    {
        attack = GetComponentInChildren<PlayerAttack>();
        shooter = GetComponentInChildren<KnifeShoot>() ?? FindAnyObjectByType<KnifeShoot>();
        body = GetComponent<SpriteRenderer>();
        controller = GetComponent<PlayerController>();
        visual = new GameObject("Combat Charge Aura").transform;
        visual.SetParent(transform, false);
        halo = Line("Soft halo", 49, 0.16f, true);
        core = Line("Bright rim", 49, 0.035f, true);
        for (int i = 0; i < wisps.Length; i++) wisps[i] = Line("Orbiting wisp " + i, 18, 0.075f, false);
        for (int i = 0; i < sparks.Length; i++) sparks[i] = Line("Rising spark " + i, 3, 0.035f, false);
        meleeRing = FootRing("Melee charge ring");
        readyRing = FootRing("Chain throw charge ring");
        visual.gameObject.SetActive(false);
    }

    private CombatChargeRing FootRing(string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var ring = go.AddComponent<CombatChargeRing>();
        ring.Initialize(body);
        return ring;
    }

    private LineRenderer Line(string name, int count, float width, bool loop)
    {
        var obj = new GameObject(name, typeof(LineRenderer));
        obj.transform.SetParent(visual, false);
        var line = obj.GetComponent<LineRenderer>();
        line.sharedMaterial = CombatSkillVfx.Material;
        line.useWorldSpace = false;
        line.positionCount = count;
        line.widthMultiplier = width;
        line.loop = loop;
        line.numCapVertices = 2;
        line.sortingLayerID = body != null ? body.sortingLayerID : 0;
        line.sortingOrder = (body != null ? body.sortingOrder : 0) + 2;
        return line;
    }

    private void LateUpdate()
    {
        if (visual == null) return;
        AuraKind kind = AuraKind.None;
        bool allowed = Manager.Instance != null && Manager.Instance.CanAct && Time.timeScale > 0 &&
            !GameSaveManager.BlocksGameplayInput && !NpcServicePause.BlocksWorldInput;
        var skills = PlayerCombatSkills.Current;
        Vector3 feet = controller != null ? controller.VisualFootPosition : transform.position;
        feet.y += skills != null ? skills.chargeRingYOffset : -0.18f;
        // 중심선 반지름(.48/.18, .70/.29)은 유지하고, 중간 타원을 공통 경계로 사용한다.
        Vector2 border = new Vector2(0.59f, 0.235f);
        meleeRing.Draw(feet, new Vector2(0.37f, 0.125f), border, new Color(0.55f, 0.9f, 1f),
            allowed && skills != null && skills.HeavyAttackUnlocked && attack != null && attack.isActiveAndEnabled,
            attack != null ? attack.ChargeProgress : 0f);
        readyRing.Draw(feet, border, new Vector2(0.81f, 0.345f), new Color(1f, 0.72f, 0.22f),
            allowed && shooter != null && shooter.isActiveAndEnabled && shooter.IsChainAvailable,
            shooter != null ? shooter.ChargeProgress : 0f);
        if (allowed)
        {
            if (attack != null && attack.isActiveAndEnabled && attack.IsCharging && attack.ChargeProgress >= 1f)
                kind = AuraKind.Melee;
            else if (shooter != null && shooter.isActiveAndEnabled && shooter.IsChargedThrowReady)
                kind = AuraKind.Throw;
        }
        if (kind != ActiveKind) readyAt = Time.time;
        ActiveKind = kind;
        visual.gameObject.SetActive(kind != AuraKind.None);
        if (kind == AuraKind.None) return;
        // Animator의 좌우 반전이나 이동에도 플레이어의 실제 몸 중심을 따라간다.
        visual.position = body != null ? body.bounds.center : transform.position;
        visual.rotation = Quaternion.identity;
        Color color = kind == AuraKind.Melee ? new Color(0.55f, 0.9f, 1f) : new Color(1f, 0.68f, 0.2f);
        float age = Time.time - readyAt;
        float flash = Mathf.Clamp01(1f - age / 0.25f);
        float pulse = 1f + 0.035f * Mathf.Sin(age * 8f) + flash * 0.18f;
        for (int i = 0; i < halo.positionCount; i++)
        {
            float angle = i * Mathf.PI * 2f / (halo.positionCount - 1);
            Vector3 p = Ellipse(angle, pulse);
            halo.SetPosition(i, p);
            core.SetPosition(i, p);
        }
        Tint(halo, color, 0.14f + flash * 0.2f);
        Tint(core, Color.Lerp(color, Color.white, 0.5f), 0.5f + flash * 0.5f);
        for (int i = 0; i < wisps.Length; i++)
        {
            var line = wisps[i];
            float start = age * 2.5f + i * Mathf.PI * 2f / wisps.Length;
            for (int p = 0; p < line.positionCount; p++)
                line.SetPosition(p, Ellipse(start + p * 0.065f, pulse + 0.08f));
            line.startColor = new Color(color.r, color.g, color.b, 0f);
            line.endColor = Color.Lerp(color, Color.white, 0.7f);
        }
        for (int i = 0; i < sparks.Length; i++)
        {
            float phase = Mathf.Repeat(age * 0.75f + i * 0.2f, 1f);
            float x = Mathf.Sin(i * 2.4f + age) * 0.7f;
            Vector3 p = new Vector3(x, Mathf.Lerp(-0.6f, 1.05f, phase));
            sparks[i].SetPosition(0, p - Vector3.up * 0.055f);
            sparks[i].SetPosition(1, p + Vector3.right * 0.025f);
            sparks[i].SetPosition(2, p + Vector3.up * 0.055f);
            Tint(sparks[i], color, Mathf.Sin(phase * Mathf.PI));
        }
    }

    private static Vector3 Ellipse(float angle, float scale) =>
        new Vector3(Mathf.Cos(angle) * 0.72f, Mathf.Sin(angle) * 0.9f) * scale;
    private static void Tint(LineRenderer line, Color color, float alpha)
    {
        color.a = alpha;
        line.startColor = line.endColor = color;
    }
    private void OnDisable()
    {
        ActiveKind = AuraKind.None;
        if (visual != null) visual.gameObject.SetActive(false);
        if (readyRing != null) readyRing.Hide();
        if (meleeRing != null) meleeRing.Hide();
    }
    private void OnDestroy()
    {
        if (visual != null) Destroy(visual.gameObject);
        if (readyRing != null) Destroy(readyRing.gameObject);
        if (meleeRing != null) Destroy(meleeRing.gameObject);
    }
}
