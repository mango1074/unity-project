using System;
using UnityEngine;

[DefaultExecutionOrder(-100)]
[RequireComponent(typeof(PlayerStats))]
[DisallowMultipleComponent]
public class PlayerHealth : MonoBehaviour
{
    private PlayerStats stats;
    public float Current { get; private set; }
    public float Maximum => stats != null ? stats.Current.maxHealth : 100;
    public bool IsDead => Current <= 0;
    public event Action Changed;
    public event Action Died;

    private void Awake()
    {
        stats = GetComponent<PlayerStats>();
        Current = Maximum;
    }

    private void OnEnable()
    {
        stats.Changed += OnStatsChanged;
        OnStatsChanged();
    }

    private void OnDisable() => stats.Changed -= OnStatsChanged;

    private void OnStatsChanged()
    {
        // 최대 체력 장비를 반복 착용해도 자동 회복되지 않도록 현재 체력만 제한합니다.
        Current = Mathf.Clamp(Current, 0, Maximum);
        Changed?.Invoke();
    }

    public float TakeDamage(float rawDamage)
    {
        if (IsDead || rawDamage <= 0) return 0;
        float damage = Mathf.Min(Current, rawDamage * (1 - stats.Current.defence / 100f));
        Current -= damage;
        if (IsDead)
        {
            var rb = GetComponent<Rigidbody2D>();
            if (rb != null) rb.linearVelocity = Vector2.zero;
            GetComponentInChildren<PlayerAttack>()?.CancelAttack();
            GetComponentInChildren<KnifeShoot>()?.CancelAim();
            // 사망 후 날아가던 칼이 뒤늦게 이동/공격을 발생시키지 않게 회수합니다.
            if (Manager.Instance != null && Manager.Instance.player == gameObject && Manager.Instance.pool != null)
            {
                var pools = Manager.Instance.pool.pools;
                if (pools != null && pools.Length > 0)
                    foreach (var knifeObject in pools[0])
                        if (knifeObject != null && knifeObject.activeSelf)
                            knifeObject.GetComponent<Knife>()?.KnifeCollect();
            }
            Died?.Invoke();
        }
        Changed?.Invoke();
        return damage;
    }

    public float Heal(float amount)
    {
        if (IsDead || amount <= 0) return 0;
        float restored = Mathf.Min(amount, Maximum - Current);
        Current += restored;
        Changed?.Invoke();
        return restored;
    }

    public void Revive()
    {
        Current = Maximum;
        Changed?.Invoke();
    }

    [ContextMenu("Test/Take 20 Raw Damage")]
    private void TestDamage() { if (Application.isPlaying) TakeDamage(20); }
    [ContextMenu("Test/Heal 20")]
    private void TestHeal() { if (Application.isPlaying) Heal(20); }
    [ContextMenu("Test/Revive Full Health")]
    private void TestRevive() { if (Application.isPlaying) Revive(); }
}
