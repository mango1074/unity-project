using System;
using System.Collections.Generic;
using UnityEngine;

/// 플레이어의 실제 애니메이션 프레임에 맞춰 구운 착용 외형입니다.
public sealed class EquipmentVisualFrames : ScriptableObject
{
    [Serializable]
    public class Frame
    {
        public Sprite sprite;
        public Mesh head;
        public Mesh chest;
        public Mesh feet;
        public Mesh ForSlot(EquipmentSlotType slot) => slot switch
        {
            EquipmentSlotType.Head => head, EquipmentSlotType.Chest => chest,
            EquipmentSlotType.Feet => feet, _ => null
        };
    }

    public Frame[] frames = Array.Empty<Frame>();
    public Material material;
    [Serializable]
    public class SpriteBounds
    {
        public Sprite sprite;
        public Bounds visibleBounds;
    }
    public SpriteBounds[] equipmentSprites = Array.Empty<SpriteBounds>();
    public Bounds VisibleBounds(Sprite sprite)
    {
        foreach (var entry in equipmentSprites)
            if (entry.sprite == sprite) return entry.visibleBounds;
        return sprite.bounds;
    }
    private Dictionary<Sprite, Frame> lookup;

    public Frame Find(Sprite sprite)
    {
        if (sprite == null) return null;
        if (lookup == null)
        {
            lookup = new Dictionary<Sprite, Frame>();
            foreach (var frame in frames)
                if (frame != null && frame.sprite != null) lookup[frame.sprite] = frame;
        }
        return lookup.TryGetValue(sprite, out var found) ? found : null;
    }
}
