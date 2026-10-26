if (!Application.isPlaying || GameSaveManager.Instance.MenuVisible) throw new System.Exception("Active temporary Play session required");
var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
var enemy = UnityEngine.Object.FindAnyObjectByType<Enemy>(FindObjectsInactive.Include);
if (enemy == null) throw new System.Exception("No scene enemy for drop verification");
var dataField = typeof(Enemy).GetField("enemyData", flags);
var originalData = dataField.GetValue(enemy);
var originalRandom = UnityEngine.Random.state;
var inventory = UnityEngine.Object.FindAnyObjectByType<InventoryManager>();
var results = new System.Collections.Generic.List<object>();
try
{
    var dataNames = new[] { "Zombie1", "Zombie2", "Zombie3" };
    var itemNames = new[] { "SlimeCore", "StoneCrabClaw", "ThunderEgg" };
    for (int i = 0; i < dataNames.Length; i++)
    {
        var data = UnityEditor.AssetDatabase.LoadAssetAtPath<EnemyData>("Assets/Data/EnemyData/" + dataNames[i] + ".asset");
        var wanted = UnityEditor.AssetDatabase.LoadAssetAtPath<Item>("Assets/Data/Items/Ingredients/Monsters/" + itemNames[i] + ".asset");
        dataField.SetValue(enemy, data);
        ItemPickup found = null;
        int attempt = 0;
        while (found == null && attempt++ < 32)
        {
            typeof(Enemy).GetMethod("DropItemsOnDeath", flags).Invoke(enemy, null);
            foreach (var pickup in UnityEngine.Object.FindObjectsByType<ItemPickup>(FindObjectsInactive.Include))
                if (pickup.ItemToGive == wanted && !pickup.HasBeenPickedUp) { found = pickup; break; }
        }
        if (found == null) throw new System.Exception("Drop never produced: " + wanted.itemName);
        var renderer = found.GetComponent<SpriteRenderer>();
        if (renderer == null || renderer.sprite != wanted.icon || found.GetComponent<Collider2D>() == null)
            throw new System.Exception("Missing drop visual/collider: " + wanted.itemName);
        bool collected = false;
        if (inventory.items.Count < inventory.MaxSlotCount)
        {
            Manager.Instance.player.transform.position = found.transform.position;
            found.Interact();
            collected = found.HasBeenPickedUp;
            if (!collected) throw new System.Exception("Pickup failed: " + wanted.itemName);
        }
        results.Add(new { enemy = dataNames[i], item = wanted.itemName, attempts = attempt, icon = renderer.sprite.name, worldSize = renderer.bounds.size.ToString(), collected = collected });
    }
}
finally
{
    dataField.SetValue(enemy, originalData);
    UnityEngine.Random.state = originalRandom;
}
return new { inventorySlots = inventory.items.Count, drops = results };
