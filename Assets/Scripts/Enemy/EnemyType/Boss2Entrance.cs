using System.Collections;
using UnityEngine;

public partial class Boss2
{
    [Header("Encounter Entrance")]
    [SerializeField, Min(0f)] private float entranceWarningTime = 0.6f;
    [SerializeField, Min(0.1f)] private float entranceFallTime = 0.6f;
    [SerializeField, Min(0f)] private float entranceHeight = 6f;
    private Coroutine entranceRoutine;
    public bool IsEntering { get; private set; }

    public void PlayEntrance()
    {
        Init();
        IsEntering = true;
        entranceRoutine = StartCoroutine(EntranceRoutine());
    }

    private IEnumerator EntranceRoutine()
    {
        Vector2 position = Rigidbody.position;
        Vector2 center = CenterPosition;
        Rigidbody.bodyType = RigidbodyType2D.Kinematic;
        airborne = new BossAirborneState(this, Rigidbody);
        airborne.Hide();
        if (bossHealthHUD != null) { bossHealthHUD.Show(this); healthHUDShown = true; }
        bool drawWarning = BeginGroundEffect();
        Rect[] area = { new Rect(center - LandingSize * 0.5f, LandingSize) };
        float warning = Mathf.Max(0f, entranceWarningTime);
        float fall = Mathf.Max(0.1f, entranceFallTime);
        float elapsed = 0f;
        while (elapsed < warning)
        {
            if (drawWarning) Draw(area, true, elapsed / (warning + fall), 1f);
            yield return null;
            elapsed += Time.deltaTime;
        }
        airborne.SetPosition(position + Vector2.up * entranceHeight);
        airborne.Show();
        PlayAttackAnimation(Vector2.down);
        elapsed = 0f;
        while (elapsed < fall)
        {
            if (drawWarning) Draw(area, true, (warning + elapsed) / (warning + fall), 1f);
            yield return null;
            elapsed = Mathf.Min(fall, elapsed + Time.deltaTime);
            float t = elapsed / fall;
            airborne.SetPosition(position + Vector2.up * entranceHeight * (1f - t * t));
        }
        RestoreAirborne(position);
        ClearGround();
        // 첫 등장은 전투 시작 연출이다. 공중에서는 무적이고, 착지는 피해 없이 충격파만 표시한다.
        GroundSlamEffect.Play(center, LandingSize);
        float recovery = Mathf.Max(0.1f, landingRecoveryTime);
        DelayContactDamage(recovery);
        yield return new WaitForSeconds(recovery);
        Rigidbody.bodyType = RigidbodyType2D.Dynamic;
        nextAttackTime = Time.time + 0.35f;
        IsEntering = false;
        entranceRoutine = null;
    }

    private void CancelEntrance()
    {
        if (entranceRoutine != null) StopCoroutine(entranceRoutine);
        entranceRoutine = null;
        IsEntering = false;
    }
}
