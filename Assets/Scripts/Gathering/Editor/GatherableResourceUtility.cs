using UnityEditor;
using UnityEngine;

public static class GatherableResourceUtility
{
    private const string AppleItemPath = "Assets/Data/Items/Ingredients/Apple.asset";
    private const string EggItemPath = "Assets/Data/Items/Ingredients/Egg.asset";
    private const string FishItemPath = "Assets/Data/Items/Ingredients/Fish.asset";
    private const string NestSpritePath = "Assets/Gif/Super_Retro_Collection/Resources/Characters/Animals/bird_additionnal_16x20.png";
    private const string NestSpriteName = "bird_additionnal_16x20_9";
    private const string IngredientFolder = "Assets/Data/Items/Ingredients/";
    private const string CropSheetFolder = "Assets/Gif/Super_Retro_Collection/Resources/Prefabs/Crops/Sprites/";

    [MenuItem("Tools/Gathering/사과나무 채집 지점 만들기")]
    public static void CreateAppleTree()
    {
        Select(CreateAppleTreeAt(GetSceneViewPivot()));
    }

    [MenuItem("Tools/Gathering/달걀 둥지 채집 지점 만들기")]
    public static void CreateEggNest()
    {
        Select(CreateEggNestAt(GetSceneViewPivot()));
    }

    [MenuItem("Tools/Gathering/낚시터 채집 지점 만들기")]
    public static void CreateFishingSpot()
    {
        Select(CreateFishingSpotAt(GetSceneViewPivot()));
    }

    public static GameObject CreateAppleTreeAt(Vector3 position)
    {
        Vector2[] fruitPositions = { new Vector2(-0.35f, 0.75f), new Vector2(0.3f, 0.95f), new Vector2(0.05f, 0.4f) };
        return CreateGatherable("AppleTree (Gatherable)", "사과나무", AppleItemPath, 1, 3, 2f, position,
            new Vector2(1.5f, 2f), new Vector2(0f, 0.5f), "Fruits", fruitPositions, 0.5f, new Vector2(0f, 1.7f));
    }

    // 둥지 그림은 항상 보이고, 달걀 아이콘만 채집하면 꺼진다.
    public static GameObject CreateEggNestAt(Vector3 position)
    {
        Vector2[] eggPositions = { new Vector2(-0.12f, 0.05f), new Vector2(0.14f, 0.1f) };
        GameObject root = CreateGatherable("EggNest (Gatherable)", "닭장 둥지", EggItemPath, 1, 2, 2f, position,
            new Vector2(1f, 1f), Vector2.zero, "Eggs", eggPositions, 0.35f, new Vector2(0f, 0.8f));
        if (root == null)
        {
            return null;
        }

        Sprite nest = LoadSprite(NestSpritePath, NestSpriteName);
        if (nest != null)
        {
            var nestObject = new GameObject("Nest");
            nestObject.transform.SetParent(root.transform, false);
            var renderer = nestObject.AddComponent<SpriteRenderer>();
            renderer.sprite = nest;
            renderer.sortingOrder = 2;
        }
        return root;
    }

    // 물 위에 두는 지점. 물고기 아이콘이 보이면 낚을 수 있다.
    public static GameObject CreateFishingSpotAt(Vector3 position)
    {
        Vector2[] fishPositions = { Vector2.zero };
        return CreateGatherable("FishingSpot (Gatherable)", "낚시터", FishItemPath, 1, 1, 4f, position,
            new Vector2(1f, 1f), Vector2.zero, "Fish", fishPositions, 0.5f, new Vector2(0f, 0.9f));
    }

    // cropSheet: Crops/Sprites의 crop_XX 번호
    public static GameObject CreateCropAt(Vector3 position, string resourceName, string itemName, int cropSheet,
        int ripeFrame, int seedlingFrame, int minCount = 1, int maxCount = 2)
    {
        GameObject root = CreateGatherable(itemName + "Crop (Gatherable)", resourceName, IngredientFolder + itemName + ".asset",
            minCount, maxCount, 1.5f, position, new Vector2(1f, 1.2f), new Vector2(0f, 0.3f), "Ripe", new Vector2[0], 1f,
            new Vector2(0f, 1.4f));
        if (root == null)
        {
            return null;
        }

        Sprite[] frames = LoadCropFrames(cropSheet);
        GameObject ripe = root.transform.Find("Ripe").gameObject;
        AddSprite(ripe.transform, "Plant", GetFrame(frames, ripeFrame), 2);

        var seedling = new GameObject("Seedling");
        seedling.transform.SetParent(root.transform, false);
        AddSprite(seedling.transform, "Plant", GetFrame(frames, seedlingFrame), 2);
        seedling.SetActive(false);
        SetDepletedVisual(root, seedling);
        return root;
    }

    public static GameObject CreateForageAt(Vector3 position, string resourceName, string itemName, Vector2[] iconPositions,
        float gatherSeconds = 1.5f)
    {
        return CreateGatherable(itemName + " (Gatherable)", resourceName, IngredientFolder + itemName + ".asset", 1, 2,
            gatherSeconds, position, new Vector2(1.2f, 1f), new Vector2(0f, 0.1f), "Items", iconPositions, 0.6f,
            new Vector2(0f, 0.9f));
    }

    public static GameObject CreateFruitTreeAt(Vector3 position, string resourceName, string itemName)
    {
        Vector2[] fruitPositions = { new Vector2(-0.35f, 0.75f), new Vector2(0.3f, 0.95f), new Vector2(0.05f, 0.4f) };
        return CreateGatherable(itemName + "Tree (Gatherable)", resourceName, IngredientFolder + itemName + ".asset", 1, 3, 2f,
            position, new Vector2(1.5f, 2f), new Vector2(0f, 0.5f), "Fruits", fruitPositions, 0.5f, new Vector2(0f, 1.7f));
    }

    private static Sprite[] LoadCropFrames(int cropSheet)
    {
        string path = CropSheetFolder + "crop_" + cropSheet.ToString("00") + ".png";
        var frames = new System.Collections.Generic.List<Sprite>();
        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
        {
            if (asset is Sprite sprite)
            {
                frames.Add(sprite);
            }
        }
        frames.Sort((a, b) => a.rect.x.CompareTo(b.rect.x));
        if (frames.Count == 0)
        {
            Debug.LogWarning("[GatherableResource] " + path + " 에서 작물 그림을 찾지 못했습니다.");
        }
        return frames.ToArray();
    }

    private static Sprite GetFrame(Sprite[] frames, int index)
    {
        return frames.Length == 0 ? null : frames[Mathf.Clamp(index, 0, frames.Length - 1)];
    }

    private static void AddSprite(Transform parent, string objectName, Sprite sprite, int sortingOrder)
    {
        var spriteObject = new GameObject(objectName);
        spriteObject.transform.SetParent(parent, false);
        var renderer = spriteObject.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sortingOrder = sortingOrder;
    }

    private static void SetDepletedVisual(GameObject root, GameObject visual)
    {
        var serialized = new SerializedObject(root.GetComponent<GatherableResource>());
        SerializedProperty depleted = serialized.FindProperty("depletedVisuals");
        depleted.arraySize = 1;
        depleted.GetArrayElementAtIndex(0).objectReferenceValue = visual;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static GameObject CreateGatherable(string objectName, string resourceName, string itemPath, int minCount, int maxCount,
        float gatherSeconds, Vector3 position, Vector2 areaSize, Vector2 areaOffset, string visualsName, Vector2[] iconPositions,
        float iconScale, Vector2 barOffset)
    {
        if (Application.isPlaying)
        {
            Debug.LogError("[GatherableResource] 편집 모드에서 실행하세요.");
            return null;
        }

        Item item = AssetDatabase.LoadAssetAtPath<Item>(itemPath);
        if (item == null)
        {
            Debug.LogError("[GatherableResource] " + itemPath + " 를 찾지 못했습니다.");
            return null;
        }

        var root = new GameObject(objectName);
        Undo.RegisterCreatedObjectUndo(root, "Create " + objectName);
        root.transform.position = position;

        int interactableLayer = LayerMask.NameToLayer("Interactable");
        if (interactableLayer >= 0)
        {
            root.layer = interactableLayer;
        }
        else
        {
            Debug.LogWarning("[GatherableResource] Interactable 레이어가 없어 클릭되지 않을 수 있습니다.");
        }

        var area = root.AddComponent<BoxCollider2D>();
        area.isTrigger = true;
        area.size = areaSize;
        area.offset = areaOffset;

        var visualsRoot = new GameObject(visualsName);
        visualsRoot.transform.SetParent(root.transform, false);
        foreach (Vector2 iconPosition in iconPositions)
        {
            var icon = new GameObject(item.name);
            icon.transform.SetParent(visualsRoot.transform, false);
            icon.transform.localPosition = iconPosition;
            icon.transform.localScale = Vector3.one * iconScale;
            var renderer = icon.AddComponent<SpriteRenderer>();
            renderer.sprite = item.icon;
            renderer.sortingOrder = 20;
        }

        var resource = root.AddComponent<GatherableResource>();
        var serialized = new SerializedObject(resource);
        serialized.FindProperty("resourceName").stringValue = resourceName;
        serialized.FindProperty("gatherSeconds").floatValue = gatherSeconds;

        SerializedProperty yields = serialized.FindProperty("yields");
        yields.arraySize = 1;
        SerializedProperty yield = yields.GetArrayElementAtIndex(0);
        yield.FindPropertyRelative("item").objectReferenceValue = item;
        yield.FindPropertyRelative("minCount").intValue = minCount;
        yield.FindPropertyRelative("maxCount").intValue = maxCount;

        SerializedProperty visuals = serialized.FindProperty("availableVisuals");
        visuals.arraySize = 1;
        visuals.GetArrayElementAtIndex(0).objectReferenceValue = visualsRoot;

        serialized.FindProperty("barOffset").vector2Value = barOffset;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return root;
    }

    private static Sprite LoadSprite(string path, string spriteName)
    {
        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
        {
            if (asset is Sprite sprite && sprite.name == spriteName)
            {
                return sprite;
            }
        }
        Debug.LogWarning("[GatherableResource] " + path + " 에서 " + spriteName + " 스프라이트를 찾지 못했습니다.");
        return null;
    }

    private static Vector3 GetSceneViewPivot()
    {
        if (SceneView.lastActiveSceneView == null)
        {
            return Vector3.zero;
        }
        Vector3 pivot = SceneView.lastActiveSceneView.pivot;
        return new Vector3(pivot.x, pivot.y, 0f);
    }

    private static void Select(GameObject root)
    {
        if (root == null)
        {
            return;
        }
        Selection.activeGameObject = root;
        EditorGUIUtility.PingObject(root);
    }
}
