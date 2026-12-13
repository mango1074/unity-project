using UnityEngine;

/// 마을, 건물 내부, 농장, 깊은 숲 등 지정한 구역에서 1초마다 체력을 회복한다.
[RequireComponent(typeof(PlayerHealth))]
[DisallowMultipleComponent]
public sealed class TownHealthRecovery : MonoBehaviour
{
    [SerializeField, Min(0f)] private float healthPerSecond = 5f;
    [Tooltip("자동으로 체력을 회복하는 구역의 월드 좌표입니다.")]
    [SerializeField] private Rect[] townAreas = System.Array.Empty<Rect>();

    private PlayerHealth health;
    private float elapsed;

    private void Awake() => health = GetComponent<PlayerHealth>();
    private void OnDisable() => elapsed = 0f;

    private void Update()
    {
        if (healthPerSecond <= 0f || health.IsDead || health.Current >= health.Maximum ||
            !InTown(transform.position))
        {
            elapsed = 0f;
            return;
        }
        if (GameSaveManager.BlocksGameplayInput || Time.timeScale <= 0f) return;

        elapsed += Time.deltaTime;
        if (elapsed < 1f) return;
        elapsed -= 1f;
        // 음식 회복 보너스나 초과 회복 보호막을 발동시키지 않는다.
        health.Heal(healthPerSecond, applySkillEffects: false);
    }

    private bool InTown(Vector2 position)
    {
        foreach (var area in townAreas)
            if (area.Contains(position)) return true;
        return false;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        foreach (var area in townAreas)
            Gizmos.DrawWireCube(area.center, area.size);
    }
}
