using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

internal static class GameFonts
{
    private static Font regular;
    private static Font bold;
    private static TMP_FontAsset boundRegular;
    private static TMP_FontAsset boundBold;
    private static TMP_FontAsset runtimeRegular;
    private static TMP_FontAsset runtimeBold;

    private static Font Installed => regular ??= Resources.Load<Font>("Fonts/Galmuri11");
    private static Font InstalledBold => bold ??= Resources.Load<Font>("Fonts/Galmuri11-Bold");

    internal static Font Regular => Resolve(null);

    internal static Font Resolve(Font fallback) => Installed ?? fallback
        ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRuntimeFallbacks()
    {
        CleanupRuntimeFallbacks();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        EnsureRuntimeFallbacks();
        Application.quitting -= CleanupRuntimeFallbacks;
        Application.quitting += CleanupRuntimeFallbacks;
#if UNITY_EDITOR
        EditorApplication.playModeStateChanged -= HandlePlayModeState;
        EditorApplication.playModeStateChanged += HandlePlayModeState;
#endif
        SceneManager.sceneLoaded -= ApplyScene;
        SceneManager.sceneLoaded += ApplyScene;
    }

#if UNITY_EDITOR
    private static void HandlePlayModeState(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingPlayMode) CleanupRuntimeFallbacks();
    }
#endif

    private static void EnsureRuntimeFallbacks()
    {
        boundRegular = TMP_Settings.defaultFontAsset ?? Resources.Load<TMP_FontAsset>("Fonts/Galmuri11 SDF");
        boundBold = Resources.Load<TMP_FontAsset>("Fonts/Galmuri11-Bold SDF");
        AttachFallback(boundRegular, Installed, ref runtimeRegular);
        AttachFallback(boundBold, InstalledBold, ref runtimeBold);
    }

    private static void AttachFallback(TMP_FontAsset host, Font source, ref TMP_FontAsset runtime)
    {
        if (host == null || source == null) return;
        if (runtime == null)
        {
            runtime = TMP_FontAsset.CreateFontAsset(source, 48, 6, GlyphRenderMode.SDFAA, 1024, 1024,
                AtlasPopulationMode.Dynamic, true);
            if (runtime == null) return;
            runtime.name = host.name + " (Runtime Fallback)";
            MarkDontSave(runtime);
        }
        host.fallbackFontAssetTable ??= new List<TMP_FontAsset>();
        if (!host.fallbackFontAssetTable.Contains(runtime)) host.fallbackFontAssetTable.Add(runtime);
    }

    private static void MarkDontSave(TMP_FontAsset font)
    {
        font.hideFlags = HideFlags.DontSave;
        if (font.material != null) font.material.hideFlags = HideFlags.DontSave;
        if (font.atlasTextures == null) return;
        foreach (var texture in font.atlasTextures)
            if (texture != null) texture.hideFlags = HideFlags.DontSave;
    }

    private static void CleanupRuntimeFallbacks()
    {
        DetachFallback(boundRegular, ref runtimeRegular);
        DetachFallback(boundBold, ref runtimeBold);
        boundRegular = null;
        boundBold = null;
    }

    private static void DetachFallback(TMP_FontAsset host, ref TMP_FontAsset runtime)
    {
        if (host != null && host.fallbackFontAssetTable != null && runtime != null)
            host.fallbackFontAssetTable.Remove(runtime);
        if (runtime == null) return;
        if (runtime.material != null) Object.DestroyImmediate(runtime.material);
        if (runtime.atlasTextures != null)
            foreach (var texture in runtime.atlasTextures)
                if (texture != null) Object.DestroyImmediate(texture);
        Object.DestroyImmediate(runtime);
        runtime = null;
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
