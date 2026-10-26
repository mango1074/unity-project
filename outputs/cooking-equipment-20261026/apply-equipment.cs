// Unity MCP / CodeDom method body. Changes only three cooking UI illustrations in 정은기.
var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
if(Application.isPlaying||scene.path!="Assets/Scenes/정은기.unity")throw new System.Exception("정은기 씬 편집 모드에서 실행하세요.");
var folder="Assets/Art/UI/PixelLab/CookingEquipment/";
var ids=new[]{"oven-open-v2","frying-pan-burner","cooking-pot-burner"};
var sprites=new System.Collections.Generic.Dictionary<string,Sprite>();
foreach(var id in ids)
{
    string path=folder+id+".png";
    UnityEditor.AssetDatabase.ImportAsset(path,UnityEditor.ImportAssetOptions.ForceSynchronousImport);
    var importer=(UnityEditor.TextureImporter)UnityEditor.AssetImporter.GetAtPath(path);
    importer.textureType=UnityEditor.TextureImporterType.Sprite;
    importer.spriteImportMode=UnityEditor.SpriteImportMode.Single;
    importer.spritePixelsPerUnit=128;
    importer.filterMode=FilterMode.Point;
    importer.textureCompression=UnityEditor.TextureImporterCompression.Uncompressed;
    importer.mipmapEnabled=false;importer.alphaIsTransparency=true;
    importer.npotScale=UnityEditor.TextureImporterNPOTScale.None;
    var settings=new UnityEditor.TextureImporterSettings();importer.ReadTextureSettings(settings);
    settings.spriteMeshType=SpriteMeshType.FullRect;importer.SetTextureSettings(settings);
    importer.SaveAndReimport();
    sprites[id]=UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(path);
    if(sprites[id]==null)throw new System.Exception("Missing sprite: "+path);
}
var results=new System.Collections.Generic.List<object>();
foreach(var station in UnityEngine.Object.FindObjectsByType<TimedCookingStation>(FindObjectsInactive.Include))
{
    var data=new UnityEditor.SerializedObject(station);
    var type=(ItemProcessType)data.FindProperty("processType").intValue;
    if(type!=ItemProcessType.Oven&&type!=ItemProcessType.Fry&&type!=ItemProcessType.Boil)continue;
    var ui=(GameObject)data.FindProperty("cookingUI").objectReferenceValue;
    var stage=ui.transform.Find("Cooking Card/VisualStage");
    string bodyName=type==ItemProcessType.Oven?"OvenBody":type==ItemProcessType.Fry?"FryingPan":"CookingPot";
    string spriteId=type==ItemProcessType.Oven?ids[0]:type==ItemProcessType.Fry?ids[1]:ids[2];
    var image=stage.Find(bodyName).GetComponent<UnityEngine.UI.Image>();
    UnityEditor.Undo.RecordObjects(new UnityEngine.Object[]{image,image.rectTransform},"Replace cooking equipment art");
    image.sprite=sprites[spriteId];image.type=UnityEngine.UI.Image.Type.Simple;
    image.color=Color.white;image.preserveAspect=true;image.useSpriteMesh=false;image.raycastTarget=false;
    var rect=image.rectTransform;rect.anchorMin=rect.anchorMax=new Vector2(0.5f,0.5f);
    rect.pivot=new Vector2(0.5f,0.5f);rect.anchoredPosition=Vector2.zero;rect.sizeDelta=new Vector2(320,320);
    rect.localScale=Vector3.one;rect.localRotation=Quaternion.identity;
    // The new complete illustration contains its own burner/rack/fire. Retain old objects disabled for recovery.
    foreach(Transform child in stage)
    {
        string name=child.name;
        if(name=="Burner"||name.StartsWith("BurnerFlame")||name.StartsWith("Steam")||
           name=="OvenHeatGlow"||name=="OvenRack"||name.StartsWith("OvenFlame"))
        {
            UnityEditor.Undo.RecordObject(child.gameObject,"Hide replaced equipment fragments");
            child.gameObject.SetActive(false);
        }
    }
    var food=(UnityEngine.UI.Image)data.FindProperty("foodImage").objectReferenceValue;
    UnityEditor.Undo.RecordObjects(new UnityEngine.Object[]{food,food.rectTransform},"Align ingredient inside equipment");
    food.type=UnityEngine.UI.Image.Type.Simple;food.preserveAspect=true;food.useSpriteMesh=false;food.raycastTarget=false;
    food.rectTransform.anchorMin=food.rectTransform.anchorMax=new Vector2(0.5f,0.5f);
    food.rectTransform.pivot=new Vector2(0.5f,0.5f);food.rectTransform.localScale=Vector3.one;
    food.rectTransform.anchoredPosition=type==ItemProcessType.Oven?new Vector2(0,-25):type==ItemProcessType.Fry?new Vector2(-20,25):new Vector2(0,72);
    float size=type==ItemProcessType.Oven?92:type==ItemProcessType.Fry?80:78;
    food.rectTransform.sizeDelta=new Vector2(size,size);food.transform.SetAsLastSibling();
    UnityEditor.Undo.RecordObject(ui,"Keep cooking panel closed in edit mode");ui.SetActive(false);
    results.Add(new{station=station.name,sprite=spriteId,ingredientPosition=food.rectTransform.anchoredPosition.ToString()});
}
UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
return new{applied=results,saved=!scene.isDirty};
