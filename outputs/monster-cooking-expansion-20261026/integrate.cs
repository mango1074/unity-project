// Unity MCP / CodeDom method body. No runtime script modifications.
var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
if (Application.isPlaying || scene.path != "Assets/Scenes/정은기.unity") throw new System.Exception("정은기 씬 편집 모드가 필요합니다.");
var art = "Assets/Art/Items/MonsterCookingExpansion/";
string[] spriteIds = {"slime-core","slime-pudding","slime-skewer","stonecrab-claw-v2","stonecrab-steamed-v2","stonecrab-soup","thunder-egg","thunder-omelette","thunder-steamed-egg"};
var icons = new System.Collections.Generic.Dictionary<string,Sprite>();
foreach (var id in spriteIds)
{
    string path = art + id + ".png";
    UnityEditor.AssetDatabase.ImportAsset(path, UnityEditor.ImportAssetOptions.ForceSynchronousImport);
    var importer = (UnityEditor.TextureImporter)UnityEditor.AssetImporter.GetAtPath(path);
    importer.textureType = UnityEditor.TextureImporterType.Sprite;
    importer.spriteImportMode = UnityEditor.SpriteImportMode.Single;
    importer.spritePixelsPerUnit = 64;
    importer.filterMode = FilterMode.Point;
    importer.mipmapEnabled = false;
    importer.alphaIsTransparency = true;
    importer.textureCompression = UnityEditor.TextureImporterCompression.Uncompressed;
    importer.npotScale = UnityEditor.TextureImporterNPOTScale.None;
    var settings = new UnityEditor.TextureImporterSettings();
    importer.ReadTextureSettings(settings);
    settings.spriteMeshType = SpriteMeshType.FullRect;
    importer.SetTextureSettings(settings);
    importer.SaveAndReimport();
    icons[id] = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(path);
    if (icons[id] == null) throw new System.Exception("Sprite missing: " + id);
}
var ingredientPath = "Assets/Data/Items/Ingredients/Monsters/";
var preparedPath = "Assets/Data/Items/PreparedIngredients/Monsters/";
var dishPath = "Assets/Data/Items/Dishes/Monsters/";
var recipePath = "Assets/Data/Recipes/Monsters/";
var buffPath = "Assets/Data/Stats/FoodBuffs/Monsters/";
System.Func<string, System.Type, ScriptableObject> asset = (path,type) =>
{
    var value = UnityEditor.AssetDatabase.LoadAssetAtPath(path,type) as ScriptableObject;
    if(value == null) {value=ScriptableObject.CreateInstance(type); UnityEditor.AssetDatabase.CreateAsset(value,path);}
    return value;
};
var items = new System.Collections.Generic.Dictionary<string,Item>();
System.Action<string,int,string,ItemType,string,int,string> item = (key,id,title,type,icon,price,description) =>
{
    string folder = type == ItemType.Ingredient ? ingredientPath : type == ItemType.PreparedIngredient ? preparedPath : dishPath;
    var value = (Item)asset(folder+key+".asset",typeof(Item));
    value.itemId=id; value.itemName=title;value.itemType=type;value.icon=icons[icon];
    value.price=price;value.description=description;value.effectType=ItemEffectType.Sell;
    value.heatProfile=ItemHeatProfile.SteadyRise;
    items[key]=value;
};
item("SlimeCore",3016,"맑은 젤리핵",ItemType.Ingredient,"slime-core",80,"몬스터에게서 얻는 맑은 푸른 젤리 재료. 냄비로 푸딩을 만들거나 스토브로 젤리 구슬꼬치를 만들 수 있다.");
item("SlimePudding",3017,"슬라임 푸딩",ItemType.Dish,"slime-pudding",280,"젤리핵을 냄비에서 녹여 굳힌 탱글한 푸딩. 체력 30 회복, 60초 동안 최대 체력 +10.");
item("SlimeSkewer",3018,"젤리 구슬꼬치",ItemType.Dish,"slime-skewer",320,"젤리핵을 구슬 모양으로 빚어 스토브에서 살짝 구운 꼬치. 체력 15 회복, 60초 동안 투척 공격력 +2.");
item("StoneCrabClaw",3019,"돌껍질 집게살",ItemType.Ingredient,"stonecrab-claw-v2",130,"단단한 돌껍질 안에 흰 속살이 든 집게발. 냄비에 찌거나 손질한 뒤 수프로 끓일 수 있다.");
item("PreparedStoneCrabClaw",3020,"손질한 집게살",ItemType.PreparedIngredient,"stonecrab-claw-v2",170,"돌껍질을 갈라 수프에 넣기 좋게 손질한 집게살. 냄비에 끓이면 집게살 수프가 된다.");
item("SteamedStoneCrab",3021,"집게살 찜",ItemType.Dish,"stonecrab-steamed-v2",480,"냄비에 촉촉하게 쪄 낸 집게살. 체력 25 회복, 60초 동안 방어력 +5.");
item("StoneCrabSoup",3022,"집게살 수프",ItemType.Dish,"stonecrab-soup",520,"손질한 집게살을 넣고 끓인 부드러운 수프. 체력 40 회복, 60초 동안 최대 체력 +25.");
item("ThunderEgg",3023,"번개알",ItemType.Ingredient,"thunder-egg",150,"번개무늬가 새겨진 황금빛 알. 프라이팬으로 오믈렛을 만들거나 냄비로 달걀찜을 만들 수 있다.");
item("ThunderOmelette",3024,"번개 오믈렛",ItemType.Dish,"thunder-omelette",500,"프라이팬에 노릇하게 접어 구운 오믈렛. 체력 20 회복, 60초 동안 근접 공격력 +3.");
item("ThunderSteamedEgg",3025,"황금 달걀찜",ItemType.Dish,"thunder-steamed-egg",560,"냄비에서 부드럽게 익힌 황금빛 달걀찜. 체력 35 회복, 60초 동안 투척 공격력 +3.");
var recipes = new System.Collections.Generic.List<CookingRecipe>();
System.Action<string,string,string,string,ItemProcessType,bool> recipe = (file,id,input,output,process,sliceFirst) =>
{
    var value=(CookingRecipe)asset(recipePath+file+".asset",typeof(CookingRecipe));
    var so=new UnityEditor.SerializedObject(value);
    so.FindProperty("recipeId").stringValue=id;
    so.FindProperty("displayName").stringValue=items[output].itemName;
    so.FindProperty("description").stringValue=items[output].description+" 레시피 해금 후 안내된 조리 순서를 따라 만드세요.";
    so.FindProperty("icon").objectReferenceValue=items[output].icon;
    so.FindProperty("resultItem").objectReferenceValue=items[output];
    so.FindProperty("unlockedByDefault").boolValue=false;
    var ingredients=so.FindProperty("ingredients");ingredients.arraySize=1;
    ingredients.GetArrayElementAtIndex(0).FindPropertyRelative("item").objectReferenceValue=items[input];
    ingredients.GetArrayElementAtIndex(0).FindPropertyRelative("amount").intValue=1;
    var steps=so.FindProperty("steps");steps.arraySize=sliceFirst?2:1;
    if(sliceFirst)
    {
        var first=steps.GetArrayElementAtIndex(0);
        first.FindPropertyRelative("inputItem").objectReferenceValue=items[input];
        first.FindPropertyRelative("processType").intValue=(int)ItemProcessType.Slice;
        first.FindPropertyRelative("outputItem").objectReferenceValue=items["PreparedStoneCrabClaw"];
    }
    var last=steps.GetArrayElementAtIndex(steps.arraySize-1);
    last.FindPropertyRelative("inputItem").objectReferenceValue=items[sliceFirst?"PreparedStoneCrabClaw":input];
    last.FindPropertyRelative("processType").intValue=(int)process;
    last.FindPropertyRelative("outputItem").objectReferenceValue=items[output];
    so.ApplyModifiedPropertiesWithoutUndo();recipes.Add(value);
};
recipe("SlimePuddingRecipe","monster_slime_pudding","SlimeCore","SlimePudding",ItemProcessType.Boil,false);
recipe("SlimeSkewerRecipe","monster_slime_skewer","SlimeCore","SlimeSkewer",ItemProcessType.Stove,false);
recipe("SteamedStoneCrabRecipe","monster_stonecrab_steamed","StoneCrabClaw","SteamedStoneCrab",ItemProcessType.Boil,false);
recipe("StoneCrabSoupRecipe","monster_stonecrab_soup","StoneCrabClaw","StoneCrabSoup",ItemProcessType.Boil,true);
recipe("ThunderOmeletteRecipe","monster_thunder_omelette","ThunderEgg","ThunderOmelette",ItemProcessType.Fry,false);
recipe("ThunderSteamedEggRecipe","monster_thunder_steamed_egg","ThunderEgg","ThunderSteamedEgg",ItemProcessType.Boil,false);
var processLists=new System.Collections.Generic.Dictionary<Item,System.Collections.Generic.List<ItemProcessResult>>();
foreach(var value in items.Values)processLists[value]=new System.Collections.Generic.List<ItemProcessResult>();
foreach(var value in recipes)foreach(var step in value.Steps)
    processLists[step.InputItem].Add(new ItemProcessResult{processType=step.ProcessType,resultItem=step.OutputItem,requiredRecipe=step.OutputItem.itemType==ItemType.Dish?value:null});
foreach(var pair in processLists)
{
    var so=new UnityEditor.SerializedObject(pair.Key);var list=so.FindProperty("processResults");list.arraySize=pair.Value.Count;
    for(int i=0;i<pair.Value.Count;i++)
    {
        var entry=list.GetArrayElementAtIndex(i);var link=pair.Value[i];
        entry.FindPropertyRelative("processType").intValue=(int)link.processType;
        entry.FindPropertyRelative("resultItem").objectReferenceValue=link.resultItem;
        entry.FindPropertyRelative("requiredRecipe").objectReferenceValue=link.requiredRecipe;
    }
    so.ApplyModifiedPropertiesWithoutUndo();UnityEditor.EditorUtility.SetDirty(pair.Key);UnityEditor.AssetDatabase.SaveAssetIfDirty(pair.Key);
}
var db=UnityEditor.AssetDatabase.LoadAssetAtPath<RecipeDatabase>("Assets/Data/Recipes/RecipeDatabase.asset");
var dbSO=new UnityEditor.SerializedObject(db);var dbList=dbSO.FindProperty("recipes");
foreach(var value in recipes)
{
    bool exists=false;for(int i=0;i<dbList.arraySize;i++)if(dbList.GetArrayElementAtIndex(i).objectReferenceValue==value)exists=true;
    if(!exists){int index=dbList.arraySize;dbList.arraySize++;dbList.GetArrayElementAtIndex(index).objectReferenceValue=value;}
    UnityEditor.AssetDatabase.SaveAssetIfDirty(value);
}
dbSO.ApplyModifiedPropertiesWithoutUndo();UnityEditor.AssetDatabase.SaveAssetIfDirty(db);
var buffs=new System.Collections.Generic.List<FoodBuffData>();
System.Action<string,float,StatValues> buff=(key,heal,bonus)=>
{
    var value=(FoodBuffData)asset(buffPath+key+"Buff.asset",typeof(FoodBuffData));
    value.food=items[key];value.healAmount=heal;value.duration=60;value.bonus=bonus;
    UnityEditor.EditorUtility.SetDirty(value);UnityEditor.AssetDatabase.SaveAssetIfDirty(value);buffs.Add(value);
};
buff("SlimePudding",30,new StatValues{maxHealth=10});
buff("SlimeSkewer",15,new StatValues{throwDamage=2});
buff("SteamedStoneCrab",25,new StatValues{defence=5});
buff("StoneCrabSoup",40,new StatValues{maxHealth=25});
buff("ThunderOmelette",20,new StatValues{meleeDamage=3});
buff("ThunderSteamedEgg",35,new StatValues{throwDamage=3});
var consumer=GameObject.Find("Characters/Player").GetComponent<PlayerFoodConsumer>();
UnityEditor.Undo.RecordObject(consumer,"Register monster expansion foods");
var foodSO=new UnityEditor.SerializedObject(consumer);var foodList=foodSO.FindProperty("foods");
foreach(var value in buffs)
{
    bool exists=false;for(int i=0;i<foodList.arraySize;i++)if(foodList.GetArrayElementAtIndex(i).objectReferenceValue==value)exists=true;
    if(!exists){int index=foodList.arraySize;foodList.arraySize++;foodList.GetArrayElementAtIndex(index).objectReferenceValue=value;}
}
foodSO.ApplyModifiedPropertiesWithoutUndo();
System.Action<string,string,float> drop=(enemyName,key,chance)=>
{
    var data=UnityEditor.AssetDatabase.LoadAssetAtPath<EnemyData>("Assets/Data/EnemyData/"+enemyName+".asset");
    var drops=new System.Collections.Generic.List<EnemyItemDrop>(data.deathDrops);
    var found=drops.Find(d=>d!=null&&d.item==items[key]);
    if(found==null)drops.Add(new EnemyItemDrop{item=items[key],chancePercent=chance});else found.chancePercent=chance;
    data.deathDrops=drops.ToArray();UnityEditor.EditorUtility.SetDirty(data);UnityEditor.AssetDatabase.SaveAssetIfDirty(data);
};
drop("Zombie1","SlimeCore",35);drop("Zombie2","StoneCrabClaw",30);drop("Zombie3","ThunderEgg",25);
var catalog=SaveAssetCatalogBuilder.Refresh();
foreach(var value in items.Values)if(catalog.Resolve(catalog.GetId(value))!=value)throw new System.Exception("Missing save reference: "+value.name);
UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
return new{items=items.Count,recipes=recipes.Count,foodEffects=buffs.Count,registeredFoods=consumer.Foods.Count,saved=!scene.isDirty};
