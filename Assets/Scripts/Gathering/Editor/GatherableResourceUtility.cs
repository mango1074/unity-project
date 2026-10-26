using UnityEditor;
using UnityEngine;

public static class GatherableResourceUtility
{
    private const string AppleItemPath = "Assets/Data/Items/Ingredients/Apple.asset";

    [MenuItem("Tools/Gathering/사과나무 채집 지점 만들기")]
    public static void CreateAppleTree()
    {
        if (Application.isPlaying)
        {
            Debug.LogError("[GatherableResource] 편집 모드에서 실행하세요.");
            return;
        }

        Item apple = AssetDatabase.LoadAssetAtPath<Item>(AppleItemPath);
        if (apple == null)
        {
            Debug.LogError("[GatherableResource] " + AppleItemPath + " 를 찾지 못했습니다.");
            return;
        }

        var root = new GameObject("AppleTree (Gatherable)");
        Undo.RegisterCreatedObjectUndo(root, "Create Apple Tree");

        if (SceneView.lastActiveSceneView != null)
        {
            Vector3 pivot = SceneView.lastActiveSceneView.pivot;
            root.transform.position = new Vector3(pivot.x, pivot.y, 0f);
        }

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
        area.size = new Vector2(1.5f, 2f);
        area.offset = new Vector2(0f, 0.5f);

        var fruits = new GameObject("Fruits");
        fruits.transform.SetParent(root.transform, false);
        Vector2[] fruitPositions = { new Vector2(-0.35f, 0.75f), new Vector2(0.3f, 0.95f), new Vector2(0.05f, 0.4f) };
        foreach (Vector2 position in fruitPositions)
        {
            var fruit = new GameObject("Apple");
            fruit.transform.SetParent(fruits.transform, false);
            fruit.transform.localPosition = position;
            fruit.transform.localScale = Vector3.one * 0.5f;
            var renderer = fruit.AddComponent<SpriteRenderer>();
            renderer.sprite = apple.icon;
            renderer.sortingOrder = 20;
        }

        var resource = root.AddComponent<GatherableResource>();
        var serialized = new SerializedObject(resource);
        serialized.FindProperty("resourceName").stringValue = "사과나무";

        SerializedProperty yields = serialized.FindProperty("yields");
        yields.arraySize = 1;
        SerializedProperty appleYield = yields.GetArrayElementAtIndex(0);
        appleYield.FindPropertyRelative("item").objectReferenceValue = apple;
        appleYield.FindPropertyRelative("minCount").intValue = 1;
        appleYield.FindPropertyRelative("maxCount").intValue = 3;

        SerializedProperty visuals = serialized.FindProperty("availableVisuals");
        visuals.arraySize = 1;
        visuals.GetArrayElementAtIndex(0).objectReferenceValue = fruits;

        serialized.FindProperty("barOffset").vector2Value = new Vector2(0f, 1.7f);
        serialized.ApplyModifiedPropertiesWithoutUndo();

        Selection.activeGameObject = root;
        EditorGUIUtility.PingObject(root);
    }
}
