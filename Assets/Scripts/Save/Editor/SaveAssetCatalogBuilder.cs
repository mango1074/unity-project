using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

public sealed class SaveAssetCatalogBuilder : IPreprocessBuildWithReport
{
    public const string CatalogPath = "Assets/Save/SaveItemCatalog.asset";
    public int callbackOrder => 0;

    [InitializeOnLoadMethod]
    private static void Initialize()
    {
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    private static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingEditMode) Refresh();
    }

    [MenuItem("Tools/Save/Refresh Item Catalog")]
    public static SaveAssetCatalog Refresh()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Save")) AssetDatabase.CreateFolder("Assets", "Save");
        var catalog = AssetDatabase.LoadAssetAtPath<SaveAssetCatalog>(CatalogPath);
        if (catalog == null)
        {
            catalog = UnityEngine.ScriptableObject.CreateInstance<SaveAssetCatalog>();
            AssetDatabase.CreateAsset(catalog, CatalogPath);
        }
        string[] ids = AssetDatabase.FindAssets("t:Item", new[] { "Assets" });
        System.Array.Sort(ids, System.StringComparer.Ordinal);
        var entries = new List<SaveAssetCatalog.Entry>();
        foreach (string id in ids)
        {
            var item = AssetDatabase.LoadAssetAtPath<Item>(AssetDatabase.GUIDToAssetPath(id));
            if (item != null) entries.Add(new SaveAssetCatalog.Entry { id = id, item = item });
        }
        catalog.SetEntries(entries.ToArray());
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssetIfDirty(catalog);
        return catalog;
    }

    public void OnPreprocessBuild(BuildReport report) => Refresh();
}
