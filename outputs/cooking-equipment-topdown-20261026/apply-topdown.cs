// Unity MCP / CodeDom method body; only Fry and Boil UI images are changed.
var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
if(Application.isPlaying||scene.path!="Assets/Scenes/정은기.unity")throw new System.Exception("정은기 씬 편집 모드가 필요합니다.");
var ids=new[]{"frying-pan-topdown","cooking-pot-topdown-pixellab"};
var sprites=new System.Collections.Generic.Dictionary<string,Sprite>();
foreach(var id in ids)
{
    string path="Assets/Art/UI/PixelLab/CookingEquipment/"+id+".png";
    UnityEditor.AssetDatabase.ImportAsset(path,UnityEditor.ImportAssetOptions.ForceSynchronousImport);
    var importer=(UnityEditor.TextureImporter)UnityEditor.AssetImporter.GetAtPath(path);
    importer.textureType=UnityEditor.TextureImporterType.Sprite;importer.spriteImportMode=UnityEditor.SpriteImportMode.Single;
    importer.spritePixelsPerUnit=128;importer.filterMode=FilterMode.Point;importer.mipmapEnabled=false;
    importer.alphaIsTransparency=true;importer.textureCompression=UnityEditor.TextureImporterCompression.Uncompressed;
    importer.npotScale=UnityEditor.TextureImporterNPOTScale.None;
    var settings=new UnityEditor.TextureImporterSettings();importer.ReadTextureSettings(settings);
    settings.spriteMeshType=SpriteMeshType.FullRect;importer.SetTextureSettings(settings);importer.SaveAndReimport();
    sprites[id]=UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(path);
}
var rows=new System.Collections.Generic.List<object>();
foreach(var station in UnityEngine.Object.FindObjectsByType<TimedCookingStation>(FindObjectsInactive.Include))
{
    var data=new UnityEditor.SerializedObject(station);var type=(ItemProcessType)data.FindProperty("processType").intValue;
    if(type!=ItemProcessType.Fry&&type!=ItemProcessType.Boil)continue;
    var ui=(GameObject)data.FindProperty("cookingUI").objectReferenceValue;
    var body=ui.transform.Find("Cooking Card/VisualStage/"+(type==ItemProcessType.Fry?"FryingPan":"CookingPot")).GetComponent<UnityEngine.UI.Image>();
    var food=(UnityEngine.UI.Image)data.FindProperty("foodImage").objectReferenceValue;
    UnityEditor.Undo.RecordObjects(new UnityEngine.Object[]{body,food,food.rectTransform},"Apply PixelLab top-down equipment");
    body.sprite=sprites[type==ItemProcessType.Fry?ids[0]:ids[1]];body.color=Color.white;
    body.type=UnityEngine.UI.Image.Type.Simple;body.preserveAspect=true;body.useSpriteMesh=false;
    food.rectTransform.anchoredPosition=type==ItemProcessType.Fry?new Vector2(-10,0):Vector2.zero;
    food.rectTransform.sizeDelta=new Vector2(96,96);food.preserveAspect=true;food.useSpriteMesh=false;
    rows.Add(new{station=station.name,sprite=body.sprite.name,ingredientPosition=food.rectTransform.anchoredPosition.ToString()});
}
UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
return new{changed=rows,saved=!scene.isDirty};
