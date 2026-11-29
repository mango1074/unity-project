using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(SpriteRenderer))]
public class CustomerAppearanceRandomizer : MonoBehaviour
{
    private const string CharacterAtlasResourcePath =
        "Characters/Characters/atlas_frame16x20";
    private const int CharacterCount = 32;
    private const int CharactersPerBlock = 8;
    private const int FramesPerCharacter = 3;
    private const int FramesPerDirectionBlock = CharactersPerBlock * FramesPerCharacter;
    private const int FramesPerCharacterBlock = FramesPerDirectionBlock * 4;
    private const int PlayerAppearanceIndex = 6;

    [Header("Random Appearance")]
    [Tooltip("플레이어와 같은 외형도 손님에게 허용할지 정합니다.")]
    [SerializeField] private bool allowPlayerAppearance;

    private static Sprite[] spritesByIndex;
    private static Dictionary<Sprite, int> spriteIndices;
    private static int lastAppearanceIndex = -1;

    private SpriteRenderer spriteRenderer;
    private int appearanceIndex = -1;

    public int AppearanceIndex => appearanceIndex;

    internal void RestoreAppearance(int index)
    {
        if (index >= 0 && index < CharacterCount) appearanceIndex = index;
    }

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        LoadCharacterSprites();
        SelectRandomAppearance();
    }

    private void LateUpdate()
    {
        if (spriteRenderer == null || spriteRenderer.sprite == null || appearanceIndex < 0)
        {
            return;
        }

        if (
            spriteIndices == null
            || !spriteIndices.TryGetValue(spriteRenderer.sprite, out int currentSpriteIndex)
        )
        {
            return;
        }

        int indexInsideBlock = currentSpriteIndex % FramesPerCharacterBlock;
        int directionIndex = indexInsideBlock / FramesPerDirectionBlock;
        int frameIndex = indexInsideBlock % FramesPerCharacter;
        int targetBlock = appearanceIndex / CharactersPerBlock;
        int targetCharacterInBlock = appearanceIndex % CharactersPerBlock;

        int targetSpriteIndex =
            targetBlock * FramesPerCharacterBlock
            + directionIndex * FramesPerDirectionBlock
            + targetCharacterInBlock * FramesPerCharacter
            + frameIndex;

        if (
            spritesByIndex != null
            && targetSpriteIndex >= 0
            && targetSpriteIndex < spritesByIndex.Length
            && spritesByIndex[targetSpriteIndex] != null
        )
        {
            spriteRenderer.sprite = spritesByIndex[targetSpriteIndex];
        }
    }

    [ContextMenu("Test/Choose Another Appearance")]
    public void SelectRandomAppearance()
    {
        int selectedIndex = UnityEngine.Random.Range(0, CharacterCount);

        for (int attempt = 0; attempt < 10; attempt++)
        {
            bool isPlayerAppearance =
                !allowPlayerAppearance && selectedIndex == PlayerAppearanceIndex;
            bool isSameAsPreviousCustomer = selectedIndex == lastAppearanceIndex;

            if (!isPlayerAppearance && !isSameAsPreviousCustomer)
            {
                break;
            }

            selectedIndex = UnityEngine.Random.Range(0, CharacterCount);
        }

        appearanceIndex = selectedIndex;
        lastAppearanceIndex = selectedIndex;
    }

    private static void LoadCharacterSprites()
    {
        if (spritesByIndex != null)
        {
            return;
        }

        Sprite[] loadedSprites = Resources.LoadAll<Sprite>(CharacterAtlasResourcePath);
        spritesByIndex = new Sprite[CharacterCount * 12];
        spriteIndices = new Dictionary<Sprite, int>(loadedSprites.Length);

        foreach (Sprite sprite in loadedSprites)
        {
            if (!TryGetSpriteIndex(sprite.name, out int index))
            {
                continue;
            }

            if (index >= 0 && index < spritesByIndex.Length)
            {
                spritesByIndex[index] = sprite;
                spriteIndices[sprite] = index;
            }
        }
    }

    private static bool TryGetSpriteIndex(string spriteName, out int index)
    {
        index = -1;
        int separatorIndex = spriteName.LastIndexOf('_');

        if (separatorIndex < 0 || separatorIndex >= spriteName.Length - 1)
        {
            return false;
        }

        return int.TryParse(spriteName.Substring(separatorIndex + 1), out index);
    }
}
