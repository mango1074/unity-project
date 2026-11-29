using System;
using UnityEngine;

/// 비행 구간 전체를 검사하여 빠른 화살도 벽이나 플레이어를 통과하지 않게 한다.
public class EnemyArrowProjectile : MonoBehaviour
{
    private const float HitRadius = 0.08f;
    private Vector2 direction;
    private float speed;
    private float remainingDistance;
    private int playerLayers;
    private int obstacleLayers;
    private Action onPlayerHit;
    private bool finished;
    internal Vector2 Origin { get; private set; }

    public static void Launch(Vector2 origin, Vector2 direction, Sprite sprite,
        float speed, float maxDistance, LayerMask playerLayers, LayerMask obstacleLayers,
        GameObject owner, Action onPlayerHit)
    {
        if (sprite == null) return;
        var root = new GameObject("Enemy4 Arrow");
        root.layer = LayerMask.NameToLayer("Ignore Raycast");
        root.transform.position = origin;
        root.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
        root.transform.localScale = Vector3.one * 0.8f;
        var renderer = root.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        SpriteRenderer source = null;
        foreach (var candidate in owner.GetComponentsInChildren<SpriteRenderer>())
        {
            if (!candidate.enabled || candidate.sprite == null) continue;
            int layer = SortingLayer.GetLayerValueFromID(candidate.sortingLayerID);
            int sourceLayer = source == null ? int.MinValue : SortingLayer.GetLayerValueFromID(source.sortingLayerID);
            if (source == null || layer > sourceLayer || (layer == sourceLayer && candidate.sortingOrder > source.sortingOrder))
                source = candidate;
        }
        if (source != null)
        {
            renderer.sharedMaterial = source.sharedMaterial;
            renderer.sortingLayerID = source.sortingLayerID;
            renderer.sortingOrder = source.sortingOrder + 2;
        }
        var arrow = root.AddComponent<EnemyArrowProjectile>();
        arrow.Origin = origin;
        arrow.direction = direction.normalized;
        arrow.speed = Mathf.Max(0.1f, speed);
        arrow.remainingDistance = Mathf.Max(0.1f, maxDistance);
        arrow.playerLayers = playerLayers;
        arrow.obstacleLayers = obstacleLayers;
        arrow.onPlayerHit = onPlayerHit;
        // 적이 죽어도 이미 발사된 화살은 수명이 끝날 때까지 계속 날아간다.
        Destroy(root, arrow.remainingDistance / arrow.speed + 0.5f);
    }

    private void Update()
    {
        if (finished) return;
        float step = Mathf.Min(remainingDistance, speed * Time.deltaTime);
        if (step <= 0f) return;
        Vector2 origin = transform.position;
        RaycastHit2D closest = default;
        bool found = false;
        foreach (var hit in Physics2D.CircleCastAll(origin, HitRadius, direction, step, playerLayers | obstacleLayers))
        {
            bool isPlayer = (playerLayers & (1 << hit.collider.gameObject.layer)) != 0;
            // 구역 감지 트리거는 벽으로 취급하지 않는다.
            if (!isPlayer && hit.collider.isTrigger) continue;
            if (!found || hit.distance < closest.distance) { closest = hit; found = true; }
        }
        if (found)
        {
            finished = true;
            transform.position = origin + direction * closest.distance;
            if ((playerLayers & (1 << closest.collider.gameObject.layer)) != 0)
                onPlayerHit?.Invoke();
            Destroy(gameObject);
            return;
        }
        transform.position = origin + direction * step;
        remainingDistance -= step;
        if (remainingDistance <= 0f) { finished = true; Destroy(gameObject); }
    }

    private void OnDestroy() => onPlayerHit = null;
}
