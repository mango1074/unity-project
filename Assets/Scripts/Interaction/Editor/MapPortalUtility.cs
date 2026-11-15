using UnityEditor;
using UnityEngine;

public static class MapPortalUtility
{
    private const string GateSpritePath = "Assets/Gif/Super_Retro_Collection/Resources/Prefabs/Torii/Sprites/torii_02.png";
    private const float GateScale = 0.6f;

    [MenuItem("Tools/Map/연결된 포털 한 쌍 만들기")]
    public static void CreatePortalPair()
    {
        Vector3 pivot = SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.pivot : Vector3.zero;
        pivot.z = 0f;
        MapPortal a = CreatePortalAt(pivot + Vector3.left * 3f, "출발지", new Vector2(0f, -1.5f));
        MapPortal b = CreatePortalAt(pivot + Vector3.right * 3f, "도착지", new Vector2(0f, -1.5f));
        Link(a, b);
        Selection.objects = new Object[] { a.gameObject, b.gameObject };
    }

    public static MapPortal CreatePortalAt(Vector3 position, string areaName, Vector2 arrivalOffset)
    {
        var root = new GameObject("Portal - " + areaName);
        Undo.RegisterCreatedObjectUndo(root, "Create Map Portal");
        root.transform.position = position;

        var trigger = root.AddComponent<BoxCollider2D>();
        trigger.isTrigger = true;
        trigger.size = new Vector2(2.6f, 0.9f);
        trigger.offset = new Vector2(0f, 0.45f);

        var gate = new GameObject("Gate");
        gate.transform.SetParent(root.transform, false);
        gate.transform.localScale = Vector3.one * GateScale;
        var renderer = gate.AddComponent<SpriteRenderer>();
        renderer.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(GateSpritePath);
        renderer.sortingOrder = 4;
        if (renderer.sprite == null)
        {
            Debug.LogWarning("[MapPortal] " + GateSpritePath + " 를 찾지 못했습니다.");
        }

        MapPortal portal = root.AddComponent<MapPortal>();
        var serialized = new SerializedObject(portal);
        serialized.FindProperty("areaName").stringValue = areaName;
        serialized.FindProperty("arrivalOffset").vector2Value = arrivalOffset;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return portal;
    }

    public static void Link(MapPortal a, MapPortal b)
    {
        SetDestination(a, b);
        SetDestination(b, a);
    }

    private static void SetDestination(MapPortal portal, MapPortal destination)
    {
        var serialized = new SerializedObject(portal);
        serialized.FindProperty("destination").objectReferenceValue = destination;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
}
