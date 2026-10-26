// Temporary unsaved Play-session screenshot setup. Replace toolName below per capture.
string toolName="Fry";
if(!Application.isPlaying||!GameSaveManager.Instance.HasSession)throw new System.Exception("Temporary active Play session required.");
var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
foreach(var s in UnityEngine.Object.FindObjectsByType<TimedCookingStation>(FindObjectsInactive.Include))typeof(TimedCookingStation).GetMethod("CancelAndClose",flags).Invoke(s,null);
var stove=UnityEngine.Object.FindAnyObjectByType<Stove>(FindObjectsInactive.Include);
typeof(Stove).GetMethod("CancelAndClose",flags).Invoke(stove,null);
var holder=UnityEngine.Object.FindAnyObjectByType<PlayerFoodHolder>();Item discarded;holder.TryTakeItem(out discarded);
string path=toolName=="Stove"?"Assets/Data/Items/PreparedIngredients/Monsters/PreparedCrimsonLoin.asset":
    toolName=="Oven"?"Assets/Data/Items/Ingredients/Monsters/CrimsonLoin.asset":
    toolName=="Fry"?"Assets/Data/Items/Ingredients/Monsters/ThunderEgg.asset":"Assets/Data/Items/Ingredients/Monsters/SlimeCore.asset";
var input=UnityEditor.AssetDatabase.LoadAssetAtPath<Item>(path);
if(!holder.TryHoldItem(input))throw new System.Exception("Cannot hold screenshot ingredient.");
UnityEngine.UI.Image food;
if(toolName=="Stove")
{
    stove.gameObject.SetActive(true);Manager.Instance.player.transform.position=stove.transform.position;
    stove.Interact();stove.OnClick();
    var hud=(StoveHUD)typeof(Stove).GetField("stoveHUD",flags).GetValue(stove);
    food=(UnityEngine.UI.Image)typeof(StoveHUD).GetField("foodImage",flags).GetValue(hud);
}
else
{
    TimedCookingStation station=null;
    foreach(var s in UnityEngine.Object.FindObjectsByType<TimedCookingStation>(FindObjectsInactive.Include))
        if(typeof(TimedCookingStation).GetField("processType",flags).GetValue(s).ToString()==toolName)station=s;
    station.gameObject.SetActive(true);Manager.Instance.player.transform.position=station.transform.position;
    station.Interact();
    if(!(bool)typeof(TimedCookingStation).GetMethod("TryStartCooking",flags).Invoke(station,null))throw new System.Exception("Cannot start screenshot cooking.");
    food=(UnityEngine.UI.Image)typeof(TimedCookingStation).GetField("foodImage",flags).GetValue(station);
}
return new{tool=toolName,foodVisible=food.enabled&&food.sprite==input.icon};
