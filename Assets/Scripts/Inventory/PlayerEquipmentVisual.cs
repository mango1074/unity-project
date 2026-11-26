using UnityEngine;

/// 몸의 각 프레임 위에 장비를 덧그립니다. 장신구에는 외형을 만들지 않습니다.
[DisallowMultipleComponent, DefaultExecutionOrder(1100)]
public sealed class PlayerEquipmentVisual : MonoBehaviour
{
    [SerializeField] private EquipmentVisualFrames frames;
    private EquipmentManager equipment;
    private SpriteRenderer body;
    private readonly EquipmentSlotType[] slots = { EquipmentSlotType.Head, EquipmentSlotType.Chest, EquipmentSlotType.Feet };
    private readonly SpriteRenderer[] renderers = new SpriteRenderer[3];
    private Animator animator;

    private void Awake()
    {
        equipment = GetComponent<EquipmentManager>();
        body = GetComponent<SpriteRenderer>();
        if (frames == null) frames = Resources.Load<EquipmentVisualFrames>("Equipment/PlayerEquipmentFrames");
        if (equipment == null || body == null || frames == null) { enabled = false; return; }
        animator = GetComponent<Animator>();
        for (int i = 0; i < slots.Length; i++)
        {
            var layer = new GameObject("Equipped " + slots[i], typeof(SpriteRenderer));
            layer.layer = body.gameObject.layer;
            layer.transform.SetParent(body.transform, false);
            renderers[i] = layer.GetComponent<SpriteRenderer>();
            renderers[i].sharedMaterial = body.sharedMaterial;
            renderers[i].enabled = false;
        }
    }

    private void LateUpdate()
    {
        var frame = frames.Find(body.sprite);
        for (int i = 0; i < slots.Length; i++)
        {
            var item = equipment.GetEquipped(slots[i]);
            var mesh = frame?.ForSlot(slots[i]);
            var sprite = item != null ? (item.equipmentVisualSprite != null ? item.equipmentVisualSprite : item.icon) : null;
            bool visible = body.enabled && equipment.isActiveAndEnabled && sprite != null && mesh != null && mesh.vertexCount > 0;
            renderers[i].enabled = visible;
            if (!visible) continue;
            // 프레임 메시는 위치를 찾는 용도로만 사용합니다. 실제로 그리는 것은 장비 그림입니다.
            var anchor = mesh.bounds;
            var source = frames.VisibleBounds(sprite);
            Vector2 area = slots[i] == EquipmentSlotType.Chest ? new Vector2(0.75f, 0.42f)
                : slots[i] == EquipmentSlotType.Head ? new Vector2(0.85f, 0.65f) : new Vector2(0.65f, 0.3f);
            float fit = Mathf.Min(area.x / Mathf.Max(0.01f, source.size.x), area.y / Mathf.Max(0.01f, source.size.y));
            var scale = new Vector3(fit * item.equipmentVisualScale.x, fit * item.equipmentVisualScale.y, 1);
            bool left = animator != null && animator.GetFloat("LastMoveX") < -0.1f;
            if (left) scale.x = -scale.x;
            var center = anchor.center;
            // 목 위로 갑옷이 올라와 눈/얼굴을 덮지 않도록 윗선을 맞춥니다.
            if (slots[i] == EquipmentSlotType.Chest)
                center.y = anchor.max.y + 1f / 16f - source.size.y * scale.y * 0.5f;
            var position = center + (Vector3)item.equipmentVisualOffset - Vector3.Scale(source.center, scale);
            if (body.flipX) { position.x = -position.x; scale.x = -scale.x; }
            if (body.flipY) { position.y = -position.y; scale.y = -scale.y; }
            position.z = 0;
            renderers[i].sprite = sprite;
            renderers[i].transform.localPosition = position;
            renderers[i].transform.localScale = scale;
            renderers[i].sortingLayerID = body.sortingLayerID;
            renderers[i].sortingOrder = body.sortingOrder + 1;
            // 피격 색상/투명도는 몸체와 함께 변합니다.
            renderers[i].color = Color.Lerp(Color.white, item.equipmentTint, 0.2f) * body.color;
        }
    }

    private void OnDisable()
    {
        foreach (var renderer in renderers) if (renderer != null) renderer.enabled = false;
    }

    private void OnDestroy()
    {
        foreach (var renderer in renderers) if (renderer != null) Destroy(renderer.gameObject);
    }
}
