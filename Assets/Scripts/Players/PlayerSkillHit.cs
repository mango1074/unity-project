using System.Collections.Generic;
using UnityEngine;

/// 다중 콜라이더 중복 타격과 벽 너머 판정을 막는 액티브 공격 공통 처리.
internal static class PlayerSkillHit
{
    internal static bool IsWall(Collider2D collider)
    {
        return collider != null && !collider.isTrigger &&
            collider.GetComponentInParent<Enemy>() == null &&
            collider.GetComponentInParent<PlayerController>() == null &&
            collider.GetComponentInParent<Knife>() == null &&
            collider.GetComponentInParent<ItemPickup>() == null;
    }

    internal static bool ClearPath(Vector2 start, Vector2 end)
    {
        foreach (var hit in Physics2D.LinecastAll(start, end))
            if (IsWall(hit.collider)) return false;
        return true;
    }

    internal static int Area(Vector2 origin, Vector2 direction, float radius, float halfAngle,
        float multiplier, HashSet<Enemy> hitEnemies)
    {
        int count = 0;
        foreach (var collider in Physics2D.OverlapCircleAll(origin, radius))
        {
            var enemy = collider.GetComponentInParent<Enemy>();
            if (enemy == null || !enemy.CanReceivePlayerAttack || hitEnemies.Contains(enemy)) continue;
            Vector2 point = collider.ClosestPoint(origin);
            Vector2 offset = point - origin;
            if (offset.sqrMagnitude > 0.01f && Vector2.Angle(direction, offset) > halfAngle) continue;
            if (!ClearPath(origin, point)) continue;
            if (enemy.ReceivePlayerAttack(false, multiplier)) { hitEnemies.Add(enemy); count++; }
        }
        return count;
    }
}
