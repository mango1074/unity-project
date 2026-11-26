using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

internal static class GameFonts
{
    private static Font regular;

    private static Font Installed => regular ??= Resources.Load<Font>("Fonts/Galmuri11");

    internal static Font Regular => Resolve(null);

    internal static Font Resolve(Font fallback) => Installed ?? fallback
        ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        SceneManager.sceneLoaded -= ApplyScene;
        SceneManager.sceneLoaded += ApplyScene;
    }

    private static void ApplyScene(Scene scene, LoadSceneMode mode)
    {
        var font = Installed;
        if (font == null) return;

        // Scene objects can retain earlier font references when the open scene is cached by the editor.
        foreach (var label in Object.FindObjectsByType<Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (label.font != font) label.font = font;

        foreach (var label in Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (label.font == font) continue;
            var previousMaterial = label.font != null ? label.font.material : null;
            label.font = font;
            if (label.TryGetComponent(out MeshRenderer renderer) &&
                (renderer.sharedMaterial == null || renderer.sharedMaterial == previousMaterial))
                renderer.sharedMaterial = font.material;
        }

        var tmp = TMP_Settings.defaultFontAsset;
        if (tmp == null || tmp.sourceFontFile != font) return;
        foreach (var label in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (label.font == tmp) continue;
            var material = label.fontSharedMaterial;
            label.font = tmp;
            if (material != null && material.mainTexture == tmp.atlasTexture)
                label.fontSharedMaterial = material;
        }
    }
}
