using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// 명시적으로 실행할 때만 장비 에셋/제작 목록/착용 프레임을 생성합니다.
public static class EquipmentExpansionBuilder
{
    private const string Root = "Assets/Data/Items/Equipment/";
    private static readonly string[] Folders = { "Hunter armor", "forager armor", "cook armor" };
    private static readonly string[,] Templates = {
        { "HunterHood", "ShellApron", "HunterBoots", "HunterCharm" },
        { "ForagerHat", "ForagerVest", "RabbitBoots", "GatheringPouch" },
        { "ChefToque", "SalamanderCoat", "KitchenShoes", "CookingTimer" }
    };
    private static readonly string[,] Sets = {
        { "견습 사냥꾼", "가죽 추적자", "강철 송곳니", "붉은 용린", "천둥 군주" },
        { "들판 채집꾼", "숲길 탐험가", "달빛 약초꾼", "고대 숲지기", "세계수 수호자" },
        { "견습 요리사", "화로 조리사", "은빛 주방장", "불꽃 연금술사", "별빛 미식가" }
    };
    private static readonly string[,] Materials = {
        { "BeastHide", "BeastFang", "ShieldCarapace", "CrimsonLoin", "ThunderEgg" },
        { "Nightcap", "BeastHide", "SlimeCore", "CarapaceMeat", "ThunderEgg" },
        { "Nightcap", "SlimeCore", "BlastScale", "CrimsonLoin", "ThunderEgg" }
    };
    private static readonly EquipmentSlotType[] Slots = { EquipmentSlotType.Head, EquipmentSlotType.Chest, EquipmentSlotType.Feet, EquipmentSlotType.Accessory };
    private static readonly string[,] Suffixes = {
        { "투구", "흉갑", "장화", "부적" }, { "모자", "작업복", "신발", "주머니" }, { "모자", "조리복", "조리화", "타이머" }
    };
    private static readonly Color[,] Tints = {
        { new Color32(158,120,81,255), new Color32(92,157,113,255), new Color32(102,167,219,255), new Color32(177,105,210,255), new Color32(241,184,74,255) },
        { new Color32(158,160,100,255), new Color32(87,167,103,255), new Color32(99,185,199,255), new Color32(168,125,211,255), new Color32(213,200,105,255) },
        { new Color32(207,197,174,255), new Color32(128,188,159,255), new Color32(133,187,226,255), new Color32(217,126,181,255), new Color32(255,211,128,255) }
    };

    [MenuItem("Tools/Equipment/Build Expanded Equipment")]
    public static void Build()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Stop Play mode first.");
        var scene = SceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/김민규.unity") throw new InvalidOperationException("Open 김민규 scene first.");
        var smith = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BlacksmithUI>(true)).Single();
        var all = AssetDatabase.FindAssets("t:Item").Select(g => AssetDatabase.LoadAssetAtPath<Item>(AssetDatabase.GUIDToAssetPath(g))).Where(i => i != null).ToArray();
        Item Find(string name) => all.Single(i => i.name == name);
        int[] prices = { 120, 350, 900, 2200, 5000 };
        int[] quantities = { 2, 4, 6, 9, 12 };
        var added = new List<BlacksmithRecipe>();
        for (int profession = 0; profession < 3; profession++)
        for (int tier = 0; tier < 5; tier++)
        for (int slot = 0; slot < 4; slot++)
        {
            string folder = slot == 3 ? "accessory" : Folders[profession];
            string key = $"{(EquipmentDiscipline)(profession + 1)}_{(EquipmentRarity)tier}_{Slots[slot]}";
            string path = Root + folder + "/" + key + ".asset";
            var item = AssetDatabase.LoadAssetAtPath<Item>(path);
            int id = 4000 + profession * 20 + tier * 4 + slot;
            if (all.Any(i => i.itemId == id && i != item)) throw new InvalidOperationException("Duplicate item ID " + id);
            bool create = item == null;
            if (create) item = ScriptableObject.CreateInstance<Item>();
            item.name = key;
            item.itemId = id;
            item.itemName = Sets[profession, tier] + " " + Suffixes[profession, slot];
            item.itemType = ItemType.Equipment;
            item.equipmentSlot = Slots[slot];
            item.equipmentRarity = (EquipmentRarity)tier;
            item.equipmentDiscipline = (EquipmentDiscipline)(profession + 1);
            item.equipmentTint = Tints[profession, tier];
            item.icon = Find(Templates[profession, slot]).icon;
            item.description = profession == 0 ? "위험한 사냥터에서 버티고 적을 제압하기 위한 장비입니다."
                : profession == 1 ? "오래 걷고 더 빠르게 재료를 모으기 위한 채집 장비입니다."
                : "섬세한 손놀림과 안정적인 불 조절을 돕는 주방 장비입니다.";
            int rank = tier + 1;
            item.price = prices[tier] / 4; // 구매 후 판매로 돈이 늘어나지 않습니다.
            item.defenceBonus = 0;
            item.equipmentBonus = default;
            item.equipmentUtility = default;
            if (slot == 0) item.equipmentBonus.maxHealth = 4 * rank;
            if (slot == 1) { item.equipmentBonus.maxHealth = 6 * rank; item.equipmentBonus.defence = 1.5f * rank; }
            if (slot == 2) item.equipmentBonus.moveSpeed = 0.1f * rank;
            if (profession == 0)
            {
                if (slot == 0) item.equipmentBonus.criticalChance = rank;
                if (slot == 1) item.equipmentBonus.defence += rank;
                if (slot == 2) item.equipmentBonus.throwDamage = 0.25f * rank;
                if (slot == 3) { item.equipmentBonus.meleeDamage = 0.5f * rank; item.equipmentUtility.monsterYieldChance = 0.04f * rank; }
            }
            else if (profession == 1)
            {
                if (slot != 3) item.equipmentUtility.gatheringSpeed = 0.025f * rank;
                else { item.equipmentUtility.gatheringYield = 0.04f * rank; item.equipmentBonus.maxHealth = 3 * rank; }
            }
            else
            {
                if (slot == 1) item.equipmentUtility.heatTolerance = 2 * rank;
                else item.equipmentUtility.cookingWindow = 0.007f * rank;
                if (slot == 3) item.equipmentUtility.heatTolerance = rank;
            }
            if (create) AssetDatabase.CreateAsset(item, path);
            EditorUtility.SetDirty(item);
            added.Add(new BlacksmithRecipe { equipment = item, material = Find(Materials[profession, tier]),
                materialCount = quantities[tier] + (slot == 1 ? 1 : 0), price = prices[tier] + slot * prices[tier] / 5 });
        }
        // 기존 장비의 GUID/능력치/획득 경로는 유지하고 분류와 외형 색만 지정합니다.
        for (int profession = 0; profession < 3; profession++)
        for (int slot = 0; slot < 4; slot++)
        {
            var item = Find(Templates[profession, slot]);
            item.equipmentDiscipline = (EquipmentDiscipline)(profession + 1);
            item.equipmentRarity = EquipmentRarity.Uncommon;
            item.equipmentTint = Tints[profession, 1];
            EditorUtility.SetDirty(item);
        }
        var smithData = new SerializedObject(smith);
        var recipes = smithData.FindProperty("recipes");
        for (int i = recipes.arraySize - 1; i >= 0; i--)
        {
            var equipment = recipes.GetArrayElementAtIndex(i).FindPropertyRelative("equipment").objectReferenceValue as Item;
            if (equipment != null && equipment.itemId >= 4000 && equipment.itemId < 4060) recipes.DeleteArrayElementAtIndex(i);
        }
        foreach (var recipe in added)
        {
            int index = recipes.arraySize++;
            var entry = recipes.GetArrayElementAtIndex(index);
            entry.FindPropertyRelative("equipment").objectReferenceValue = recipe.equipment;
            entry.FindPropertyRelative("material").objectReferenceValue = recipe.material;
            entry.FindPropertyRelative("materialCount").intValue = recipe.materialCount;
            entry.FindPropertyRelative("price").intValue = recipe.price;
        }
        smithData.ApplyModifiedProperties();
        FirstFieldEquipmentBalance.ApplyRecipes(smith, all.Concat(added.Select(r => r.equipment)).Distinct().ToArray());
        AssetDatabase.SaveAssets();
        SaveAssetCatalogBuilder.Refresh();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("장비 60종과 제작법을 연결했습니다. 착용 외형은 생성하지 않습니다.");
    }

    private static void BakeFrames(Scene scene)
    {
        const string path = "Assets/Resources/Equipment/PlayerEquipmentFrames.asset";
        if (!AssetDatabase.IsValidFolder("Assets/Resources/Equipment")) AssetDatabase.CreateFolder("Assets/Resources", "Equipment");
        var data = AssetDatabase.LoadAssetAtPath<EquipmentVisualFrames>(path);
        if (data == null) { data = ScriptableObject.CreateInstance<EquipmentVisualFrames>(); AssetDatabase.CreateAsset(data, path); }
        const string materialPath = "Assets/Resources/Equipment/PlayerEquipmentMaterial.mat";
        data.material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (data.material == null)
        {
            data.material = new Material(Shader.Find("Sprites/Default"));
            AssetDatabase.CreateAsset(data.material, materialPath);
        }
        foreach (var sub in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>()) UnityEngine.Object.DestroyImmediate(sub, true);
        var player = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<EquipmentManager>(true)).Single();
        var animator = player.GetComponent<Animator>();
        var sprites = animator.runtimeAnimatorController.animationClips.SelectMany(clip => AnimationUtility.GetObjectReferenceCurveBindings(clip)
            .SelectMany(binding => AnimationUtility.GetObjectReferenceCurve(clip, binding))).Select(key => key.value as Sprite)
            .Where(s => s != null).Concat(new[] { player.GetComponent<SpriteRenderer>().sprite }).Distinct().ToArray();
        var textures = new Dictionary<Texture2D, Texture2D>();
        var frames = new List<EquipmentVisualFrames.Frame>();
        try
        {
            foreach (var sprite in sprites)
            {
                if (!textures.TryGetValue(sprite.texture, out var readable))
                {
                    var source = sprite.texture;
                    var rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                    var previous = RenderTexture.active;
                    try
                    {
                        Graphics.Blit(source, rt); RenderTexture.active = rt;
                        readable = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
                        readable.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0); readable.Apply();
                        textures.Add(source, readable);
                    }
                    finally { RenderTexture.active = previous; RenderTexture.ReleaseTemporary(rt); }
                }
                var frame = new EquipmentVisualFrames.Frame { sprite = sprite };
                frame.head = BakePart(sprite, readable, 0, path);
                frame.chest = BakePart(sprite, readable, 1, path);
                frame.feet = BakePart(sprite, readable, 2, path);
                frames.Add(frame);
            }
            data.frames = frames.ToArray(); EditorUtility.SetDirty(data);
        }
        finally { foreach (var texture in textures.Values) UnityEngine.Object.DestroyImmediate(texture); }
    }

    private static Mesh BakePart(Sprite sprite, Texture2D texture, int part, string path)
    {
        var vertices = new List<Vector3>(); var triangles = new List<int>(); var colors = new List<Color>();
        int width = (int)sprite.rect.width, height = (int)sprite.rect.height;
        var pixels = texture.GetPixels((int)sprite.rect.x, (int)sprite.rect.y, width, height);
        bool IsBlue(Color c) => c.a > 0.5f && c.b > c.r * 1.2f && c.b > c.g * 1.05f;
        var blueRows = new int[height];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++) if (IsBlue(pixels[y * width + x])) blueRows[y]++;
        // 공격 그림은 검기까지 포함해 프레임 크기/피벗이 달라집니다.
        // 고정 좌표 대신 실제 옷 픽셀의 행을 찾아 얼굴/검기를 제외합니다.
        int threshold = Mathf.Max(3, blueRows.Max() / 2);
        int top = -1;
        for (int y = 0; y < height; y++) if (blueRows[y] >= threshold) top = y;
        int bottom = top;
        for (int y = 0; y <= top; y++) if (blueRows[y] > 0) { bottom = y; break; }
        for (int y = 0; y < sprite.rect.height; y++)
        for (int x = 0; x < sprite.rect.width; x++)
        {
            Color pixel = pixels[y * width + x];
            if (pixel.a < 0.5f) continue;
            float px = (x - sprite.pivot.x) / sprite.pixelsPerUnit;
            float py = (y - sprite.pivot.y) / sprite.pixelsPerUnit;
            bool blue = IsBlue(pixel);
            bool cloth = Mathf.Abs(pixel.r - pixel.b) < 0.12f && Mathf.Abs(pixel.g - pixel.b) < 0.12f && pixel.r > 0.45f;
            bool hair = pixel.r > 0.5f && pixel.g > 0.12f && pixel.g < 0.8f && pixel.b < 0.28f;
            bool nextToBlue = (x > 0 && IsBlue(pixels[y * width + x - 1])) || (x + 1 < width && IsBlue(pixels[y * width + x + 1]));
            bool include = top >= 0 && (part == 0 ? y > top + 1 && hair
                : part == 1 ? y >= bottom + 2 && y <= top && (blue || (cloth && nextToBlue))
                : y < bottom + 2 && y >= bottom - 2 && (blue || hair || (cloth && nextToBlue)));
            if (!include) continue;
            int v = vertices.Count; float unit = 1 / sprite.pixelsPerUnit;
            vertices.Add(new Vector3(px, py)); vertices.Add(new Vector3(px + unit, py));
            vertices.Add(new Vector3(px + unit, py + unit)); vertices.Add(new Vector3(px, py + unit));
            triangles.AddRange(new[] { v, v + 2, v + 1, v, v + 3, v + 2 });
            float shade = Mathf.Clamp(0.25f + pixel.maxColorComponent * 0.85f, 0.3f, 1);
            for (int i = 0; i < 4; i++) colors.Add(new Color(shade, shade, shade, 1));
        }
        var mesh = new Mesh { name = sprite.name + "_Equipment_" + part };
        mesh.SetVertices(vertices); mesh.SetTriangles(triangles, 0); mesh.SetColors(colors);
        mesh.uv = new Vector2[vertices.Count]; mesh.RecalculateBounds();
        AssetDatabase.AddObjectToAsset(mesh, path);
        return mesh;
    }

    [MenuItem("Tools/Equipment/Rebuild Player Appearance Frames")]
    public static void RebuildAppearance()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Stop Play mode first.");
        BakeFrames(SceneManager.GetActiveScene());
        RefreshEquipmentSpriteBounds();
        AssetDatabase.SaveAssets();
    }

    [MenuItem("Tools/Equipment/Refresh Equipment Sprite Bounds")]
    public static void RefreshEquipmentSpriteBounds()
    {
        var data = AssetDatabase.LoadAssetAtPath<EquipmentVisualFrames>("Assets/Resources/Equipment/PlayerEquipmentFrames.asset");
        if (data == null) throw new InvalidOperationException("Build player appearance frames first.");
        var sprites = AssetDatabase.FindAssets("t:Item").Select(g => AssetDatabase.LoadAssetAtPath<Item>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(i => i != null && i.itemType == ItemType.Equipment)
            .Select(i => i.equipmentVisualSprite != null ? i.equipmentVisualSprite : i.icon).Where(s => s != null).Distinct();
        var entries = new List<EquipmentVisualFrames.SpriteBounds>();
        foreach (var sprite in sprites)
        {
            var texture = sprite.texture;
            var rt = RenderTexture.GetTemporary(texture.width, texture.height, 0);
            var previous = RenderTexture.active;
            Texture2D readable = null;
            try
            {
                Graphics.Blit(texture, rt); RenderTexture.active = rt;
                readable = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false);
                readable.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0); readable.Apply();
                int minX = (int)sprite.rect.width, minY = (int)sprite.rect.height, maxX = -1, maxY = -1;
                for (int y = 0; y < sprite.rect.height; y++)
                for (int x = 0; x < sprite.rect.width; x++)
                {
                    if (readable.GetPixel((int)sprite.rect.x + x, (int)sprite.rect.y + y).a < 0.1f) continue;
                    minX = Mathf.Min(minX, x); minY = Mathf.Min(minY, y); maxX = Mathf.Max(maxX, x); maxY = Mathf.Max(maxY, y);
                }
                var bounds = sprite.bounds;
                if (maxX >= minX)
                {
                    var size = new Vector3(maxX - minX + 1, maxY - minY + 1) / sprite.pixelsPerUnit;
                    var center = (new Vector2((minX + maxX + 1) * 0.5f, (minY + maxY + 1) * 0.5f) - sprite.pivot) / sprite.pixelsPerUnit;
                    bounds = new Bounds(center, size);
                }
                entries.Add(new EquipmentVisualFrames.SpriteBounds { sprite = sprite, visibleBounds = bounds });
            }
            finally
            {
                RenderTexture.active = previous; RenderTexture.ReleaseTemporary(rt);
                if (readable != null) UnityEngine.Object.DestroyImmediate(readable);
            }
        }
        data.equipmentSprites = entries.ToArray();
        EditorUtility.SetDirty(data); AssetDatabase.SaveAssetIfDirty(data);
    }
}
