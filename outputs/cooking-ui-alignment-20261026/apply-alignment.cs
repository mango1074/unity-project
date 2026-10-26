// Unity MCP / CodeDom method body. Fit visible artwork, preserving ingredient pixel coordinates.
var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
if(Application.isPlaying||scene.path!="Assets/Scenes/정은기.unity")throw new System.Exception("정은기 씬 편집 모드가 필요합니다.");
string redPath="Assets/Art/UI/PixelLab/CookingEquipment/stove-orthographic-red.png";
UnityEditor.AssetDatabase.ImportAsset(redPath,UnityEditor.ImportAssetOptions.ForceSynchronousImport);
var importer=(UnityEditor.TextureImporter)UnityEditor.AssetImporter.GetAtPath(redPath);
importer.textureType=UnityEditor.TextureImporterType.Sprite;importer.spriteImportMode=UnityEditor.SpriteImportMode.Single;
importer.spritePixelsPerUnit=128;importer.filterMode=FilterMode.Point;importer.mipmapEnabled=false;
importer.alphaIsTransparency=true;importer.textureCompression=UnityEditor.TextureImporterCompression.Uncompressed;
importer.npotScale=UnityEditor.TextureImporterNPOTScale.None;
var settings=new UnityEditor.TextureImporterSettings();importer.ReadTextureSettings(settings);
settings.spriteMeshType=SpriteMeshType.FullRect;importer.SetTextureSettings(settings);importer.SaveAndReimport();
var bounds=new System.Collections.Generic.Dictionary<string,Rect>{
    {"oven-open-v2", new Rect(-0.4140625f,-0.390625f,0.828125f,0.78125f)},
    {"frying-pan-orthographic", new Rect(-0.2890625f,-0.4140625f,0.5859375f,0.84375f)},
    {"cooking-pot-topdown-pixellab", new Rect(-0.4375f,-0.3359375f,0.875f,0.6640625f)},
    {"stove-orthographic-red", new Rect(-0.3984375f,-0.3984375f,0.796875f,0.796875f)}
};
var rows=new System.Collections.Generic.List<object>();
System.Action<string,Transform,UnityEngine.UI.Image,UnityEngine.UI.Image> fit=(name,stage,body,food)=>
{
    var st=(RectTransform)stage;var counter=(RectTransform)stage.Find("CounterSurface");
    float counterTop=counter.anchoredPosition.y+counter.rect.height*(1-counter.pivot.y);
    float bottom=Mathf.Max(st.rect.yMin+24,counterTop+12);
    var available=Rect.MinMaxRect(st.rect.xMin+24,bottom,st.rect.xMax-24,st.rect.yMax-24);
    Rect opaque=bounds[body.sprite.name];
    Vector2 oldSize=body.rectTransform.sizeDelta;
    Vector2 oldPos=body.rectTransform.anchoredPosition;
    Vector2 foodOffset=food.rectTransform.anchoredPosition-oldPos;
    float size=Mathf.Min(oldSize.x,Mathf.Min(available.width/opaque.width,available.height/opaque.height));
    Vector2 bodyPosition=available.center-opaque.center*size;
    Vector2 foodPosition=bodyPosition+foodOffset*(size/oldSize.x);
    UnityEditor.Undo.RecordObjects(new UnityEngine.Object[]{body.rectTransform,food.rectTransform},"Align cooking artwork to UI");
    body.rectTransform.anchoredPosition=bodyPosition;
    body.rectTransform.sizeDelta=new Vector2(size,size);
    food.rectTransform.anchoredPosition=foodPosition;
    food.rectTransform.sizeDelta*=size/oldSize.x;
    var actual=new Rect(bodyPosition+opaque.position*size,opaque.size*size);
    if(actual.xMin<available.xMin-0.1f||actual.xMax>available.xMax+0.1f||actual.yMin<available.yMin-0.1f||actual.yMax>available.yMax+0.1f)
        throw new System.Exception("Equipment does not fit: "+name);
    rows.Add(new{name=name,size=size,position=bodyPosition.ToString(),foodPosition=foodPosition.ToString(),counterClearance=actual.yMin-counterTop});
};
foreach(var station in UnityEngine.Object.FindObjectsByType<TimedCookingStation>(FindObjectsInactive.Include))
{
    var so=new UnityEditor.SerializedObject(station);var type=(ItemProcessType)so.FindProperty("processType").intValue;
    var ui=(GameObject)so.FindProperty("cookingUI").objectReferenceValue;
    var stage=ui.transform.Find("Cooking Card/VisualStage");
    string child=type==ItemProcessType.Oven?"OvenBody":type==ItemProcessType.Fry?"FryingPan":"CookingPot";
    fit(type.ToString(),stage,stage.Find(child).GetComponent<UnityEngine.UI.Image>(),(UnityEngine.UI.Image)so.FindProperty("foodImage").objectReferenceValue);
}
var stove=UnityEngine.Object.FindAnyObjectByType<Stove>(FindObjectsInactive.Include);
var data=new UnityEditor.SerializedObject(stove);
var hud=(StoveHUD)data.FindProperty("stoveHUD").objectReferenceValue;
var stoveUI=(RectTransform)data.FindProperty("stoveUI").objectReferenceValue;
var stoveStage=stoveUI.Find("Cooking Card/VisualStage");
var stoveBody=stoveStage.Find("FoodUp").GetComponent<UnityEngine.UI.Image>();
UnityEditor.Undo.RecordObject(stoveBody,"Use red stove flame sprite");
stoveBody.sprite=UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(redPath);
fit("Stove",stoveStage,stoveBody,(UnityEngine.UI.Image)new UnityEditor.SerializedObject(hud).FindProperty("foodImage").objectReferenceValue);
UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
return new{aligned=rows,saved=!scene.isDirty};
