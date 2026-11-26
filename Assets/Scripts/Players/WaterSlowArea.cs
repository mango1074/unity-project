using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

/// 물이 실제로 칠해진 칸만 감속합니다. 충돌체를 추가하지 않아 칼/상호작용을 막지 않습니다.
[RequireComponent(typeof(Tilemap))]
[DisallowMultipleComponent]
public sealed class WaterSlowArea : MonoBehaviour
{
    [Tooltip("물 위에서 걷는 속도 배율. 0.5 = 평소의 절반. 칼로 이동하는 스킬에는 적용하지 않습니다.")]
    [SerializeField, Range(0.05f, 1f)] private float speedMultiplier = 0.5f;
    private Tilemap waterTiles;
    private static readonly HashSet<WaterSlowArea> ActiveAreas = new HashSet<WaterSlowArea>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetAreas() => ActiveAreas.Clear();

    private void OnEnable()
    {
        waterTiles = GetComponent<Tilemap>();
        ActiveAreas.Add(this);
    }

    private void OnDisable() => ActiveAreas.Remove(this);

    public bool ContainsFootPosition(Vector3 worldPosition)
    {
        if (waterTiles == null) waterTiles = GetComponent<Tilemap>();
        return waterTiles != null && waterTiles.HasTile(waterTiles.WorldToCell(worldPosition));
    }

    public static float GetMultiplier(Vector3 footPosition)
    {
        float multiplier = 1f;
        foreach (var area in ActiveAreas)
            if (area != null && area.isActiveAndEnabled && area.ContainsFootPosition(footPosition))
                multiplier = Mathf.Min(multiplier, Mathf.Clamp(area.speedMultiplier, 0.05f, 1f));
        return multiplier;
    }
}
