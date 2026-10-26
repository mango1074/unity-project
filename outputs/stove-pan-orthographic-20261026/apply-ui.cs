// Unity MCP / CodeDom method body. Replace two UI illustrations only.
var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
if(Application.isPlaying||scene.path!="Assets/Scenes/정은기.unity")throw new System.Exception("정은기 씬 편집 모드가 필요합니다.");
var ids=new[]{"frying-pan-orthographic","stove-orthographic"};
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
System.Action<UnityEngine.UI.Image,Sprite,float> setBody=(image,sprite,size)=>
{
    UnityEditor.Undo.RecordObjects(new UnityEngine.Object[]{image,image.rectTransform},"Apply PixelLab perpendicular artwork");
    image.sprite=sprite;image.color=Color.white;image.type=UnityEngine.UI.Image.Type.Simple;
    image.preserveAspect=true;image.useSpriteMesh=false;image.raycastTarget=false;
    var rt=image.rectTransform;rt.anchorMin=rt.anchorMax=new Vector2(0.5f,0.5f);rt.pivot=new Vector2(0.5f,0.5f);
    rt.anchoredPosition=Vector2.zero;rt.sizeDelta=new Vector2(size,size);rt.localScale=Vector3.one;rt.localRotation=Quaternion.identity;
};
System.Action<UnityEngine.UI.Image,Vector2,float> setFood=(image,pos,size)=>
{
    UnityEditor.Undo.RecordObjects(new UnityEngine.Object[]{image,image.rectTransform},"Center ingredient on top-down cooking surface");
    image.preserveAspect=true;image.useSpriteMesh=false;image.raycastTarget=false;
    image.rectTransform.anchoredPosition=pos;image.rectTransform.sizeDelta=new Vector2(size,size);
    image.transform.SetAsLastSibling();
};
foreach(var station in UnityEngine.Object.FindObjectsByType<TimedCookingStation>(FindObjectsInactive.Include))
{
    var so=new UnityEditor.SerializedObject(station);
    if((ItemProcessType)so.FindProperty("processType").intValue!=ItemProcessType.Fry)continue;
    var ui=(GameObject)so.FindProperty("cookingUI").objectReferenceValue;
    var body=ui.transform.Find("Cooking Card/VisualStage/FryingPan").GetComponent<UnityEngine.UI.Image>();
    setBody(body,sprites[ids[0]],320);
    setFood((UnityEngine.UI.Image)so.FindProperty("foodImage").objectReferenceValue,new Vector2(0,-37.5f),96);
}
var stove=UnityEngine.Object.FindAnyObjectByType<Stove>(FindObjectsInactive.Include);
var stoveData=new UnityEditor.SerializedObject(stove);
var hud=(StoveHUD)stoveData.FindProperty("stoveHUD").objectReferenceValue;
var hudData=new UnityEditor.SerializedObject(hud);
var stoveUI=(RectTransform)stoveData.FindProperty("stoveUI").objectReferenceValue;
var stage=stoveUI.Find("Cooking Card/VisualStage");
var plate=stage.Find("FoodUp").GetComponent<UnityEngine.UI.Image>();
setBody(plate,sprites[ids[1]],300);
var shadow=plate.GetComponent<UnityEngine.UI.Shadow>();
if(shadow!=null){UnityEditor.Undo.RecordObject(shadow,"Remove angled stove drop shadow");shadow.enabled=false;}
foreach(Transform child in stage)
    if(child.name=="StoveLowerBody"||child.name.StartsWith("BurnerFlame"))
    {UnityEditor.Undo.RecordObject(child.gameObject,"Hide replaced stove fragments");child.gameObject.SetActive(false);}
// Keep the particle reference valid for the existing HUD's Play/Stop calls, but hide its old side-view artwork.
var particles=stage.Find("Particle System").GetComponent<ParticleSystem>();
if(particles!=null)
{
    UnityEditor.Undo.RecordObject(particles.gameObject,"Keep stove particle reference available");particles.gameObject.SetActive(true);
    foreach(var behaviour in particles.GetComponents<Behaviour>())
        if(behaviour.GetType().Name=="UIParticle")
        {UnityEditor.Undo.RecordObject(behaviour,"Hide old particle overlay");behaviour.enabled=false;}
    var renderer=particles.GetComponent<ParticleSystemRenderer>();
    UnityEditor.Undo.RecordObjects(new UnityEngine.Object[]{particles,renderer},"Hide old stove flame rendering");
    renderer.enabled=false;var emission=particles.emission;emission.enabled=false;
    UnityEditor.Undo.RecordObject(hud,"Use new stove heat artwork");
    hudData.FindProperty("fireParticle").objectReferenceValue=particles;hudData.ApplyModifiedPropertiesWithoutUndo();
}
setFood((UnityEngine.UI.Image)hudData.FindProperty("foodImage").objectReferenceValue,new Vector2(0,14.0625f),92);
UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
return new{saved=!scene.isDirty,pan=ids[0],panCircleDiameter=75,stove=ids[1],worldObjectsChanged=false};
