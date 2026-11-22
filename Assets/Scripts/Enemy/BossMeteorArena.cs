using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

// 소환 트리거와 별개인 메테오 전용 범위. 콜라이더가 없어 플레이어/칼을 막지 않는다.
public class BossMeteorArena : MonoBehaviour
{
    [SerializeField] private Vector2 size = new Vector2(25f, 23f);
    [SerializeField] private Tilemap ground;
    [SerializeField] private LayerMask wallLayers = 1 << 7;
    private readonly List<Collider2D> obstacles = new List<Collider2D>();
    public Rect Area => new Rect((Vector2)transform.position - size * 0.5f, size);

    public void CollectCenters(Vector2 footprint, List<Vector2> results)
    {
        results.Clear();
        Rect area = Area;
        Vector2 half = footprint * 0.5f;
        for (float y = area.yMin + half.y; y <= area.yMax - half.y; y += 1f)
        for (float x = area.xMin + half.x; x <= area.xMax - half.x; x += 1f)
        {
            Vector2 center = new Vector2(x, y);
            if (CanFit(center, footprint)) results.Add(center);
        }
    }

    public bool CanFit(Vector2 center, Vector2 footprint)
    {
        Rect area = Area;
        Vector2 half = footprint * 0.5f - Vector2.one * 0.02f;
        if (!area.Contains(center - half) || !area.Contains(center + half)) return false;
        var filter = new ContactFilter2D { useTriggers = false };
        filter.SetLayerMask(wallLayers);
        if (Physics2D.OverlapBox(center, half * 2f, 0f, filter, obstacles) > 0) return false;
        // 빈 공간이나 방의 둥근 모서리까지 공격하지 않도록 범위 내부 바닥도 확인한다.
        if (ground == null) return false;
        int columns = Mathf.CeilToInt(footprint.x);
        int rows = Mathf.CeilToInt(footprint.y);
        for (int y = 0; y <= rows; y++)
        for (int x = 0; x <= columns; x++)
        {
            Vector2 point = center + new Vector2(Mathf.Lerp(-half.x, half.x, x / (float)columns),
                Mathf.Lerp(-half.y, half.y, y / (float)rows));
            if (!ground.HasTile(ground.WorldToCell(point))) return false;
        }
        return true;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.4f, 0.15f, 0.8f);
        Gizmos.DrawWireCube(transform.position, new Vector3(size.x, size.y, 0f));
    }
}
