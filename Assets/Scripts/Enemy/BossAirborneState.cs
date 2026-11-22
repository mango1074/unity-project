using UnityEngine;

// 공중 패턴 동안 외형/피격 상태를 보관한다. 취소되거나 풀에 돌아가도 원래 상태로 복구한다.
public sealed class BossAirborneState
{
    private readonly Enemy owner;
    private readonly Rigidbody2D body;
    private readonly Vector2 origin;
    private readonly Renderer[] renderers;
    private readonly bool[] renderingOff;
    private readonly SpriteRenderer[] sprites;
    private readonly Color[] colors;
    private readonly Collider2D[] colliders;
    private readonly bool[] colliderEnabled;
    private float opacity = 1f;
    public float Opacity => opacity;

    public BossAirborneState(Enemy owner, Rigidbody2D body)
    {
        this.owner = owner;
        this.body = body;
        origin = body.position;
        renderers = owner.GetComponentsInChildren<Renderer>(true);
        renderingOff = new bool[renderers.Length];
        for (int i = 0; i < renderers.Length; i++) renderingOff[i] = renderers[i].forceRenderingOff;
        sprites = owner.GetComponentsInChildren<SpriteRenderer>(true);
        colors = new Color[sprites.Length];
        for (int i = 0; i < sprites.Length; i++) colors[i] = sprites[i].color;
        colliders = owner.GetComponentsInChildren<Collider2D>(true);
        colliderEnabled = new bool[colliders.Length];
        for (int i = 0; i < colliders.Length; i++)
        {
            colliderEnabled[i] = colliders[i].enabled;
            colliders[i].enabled = false;
        }
        body.linearVelocity = Vector2.zero;
    }

    public void SetPosition(Vector2 position)
    {
        body.position = position;
        owner.transform.position = new Vector3(position.x, position.y, owner.transform.position.z);
    }

    public void SetOpacity(float value)
    {
        opacity = Mathf.Clamp01(value);
        ApplyOpacity();
    }

    // Animator가 색상 키를 덮어쓰더라도 프레임 마지막에 페이드를 유지한다.
    public void ApplyOpacity()
    {
        for (int i = 0; i < sprites.Length; i++)
        {
            if (sprites[i] == null) continue;
            Color color = colors[i];
            color.a *= opacity;
            sprites[i].color = color;
        }
    }

    public void Hide()
    {
        SetOpacity(0f);
        foreach (Renderer renderer in renderers) if (renderer != null) renderer.forceRenderingOff = true;
        SetPosition(origin);
    }

    public void Show()
    {
        SetOpacity(1f);
        for (int i = 0; i < renderers.Length; i++)
            if (renderers[i] != null) renderers[i].forceRenderingOff = renderingOff[i];
    }

    public void Restore(Vector2? position = null)
    {
        SetPosition(position ?? origin);
        body.linearVelocity = Vector2.zero;
        Show();
        for (int i = 0; i < colliders.Length; i++)
            if (colliders[i] != null) colliders[i].enabled = !owner.IsDead && colliderEnabled[i];
    }
}
