// Unity MCP / CodeDom method body. Scene editing only; original dungeon/interior cells are preserved.
var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
if (Application.isPlaying || scene.path != "Assets/Scenes/정은기.unity") throw new System.Exception("정은기 씬의 편집 모드에서 실행하세요.");
var world = GameObject.Find("World").transform;
var origin = new Vector3(50, 0, 0);
var originalGrid = GameObject.Find("World/Grid").transform;
var region = new BoundsInt(-34, -26, 0, 68, 54, 1);
var preserved = new System.Collections.Generic.Dictionary<Vector3Int, UnityEngine.Tilemaps.TileBase>();
var preview = UnityEditor.SceneManagement.EditorSceneManager.OpenPreviewScene("Temp/TownQA/정은기-before-town.unity");
try
{
    Transform original = null;
    foreach (var root in preview.GetRootGameObjects()) if (root.name == "World") original = root.transform.Find("Grid");
    foreach (string mapName in new[]{"Ground_Tilemap", "Collision_Tilemap", "Decoration_Tilemap"})
    {
        var source = original.Find(mapName).GetComponent<UnityEngine.Tilemaps.Tilemap>();
        var destination = originalGrid.Find(mapName).GetComponent<UnityEngine.Tilemaps.Tilemap>();
        UnityEditor.Undo.RecordObject(destination, "Restore original dungeon-adjacent cells");
        destination.SetTilesBlock(region, source.GetTilesBlock(region));
        var oldVillage = new BoundsInt(-10,-6,0,21,17,1);
        destination.SetTilesBlock(oldVillage,new UnityEngine.Tilemaps.TileBase[oldVillage.size.x*oldVillage.size.y]);
        var relocatedBounds = new BoundsInt(16,-26,0,68,54,1);
        destination.SetTilesBlock(relocatedBounds,new UnityEngine.Tilemaps.TileBase[relocatedBounds.size.x*relocatedBounds.size.y]);
        destination.RefreshAllTiles();
        if (mapName != "Collision_Tilemap") continue;
        foreach (var cell in new BoundsInt(-5,0,0,7,9,1).allPositionsWithin)
        {
            var tile = source.GetTile(cell);
            if (tile != null) preserved[cell] = tile;
        }
    }
}
finally { UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(preview); }
var town = world.Find("TownGrid");
if (town == null)
{
    var go = new GameObject("TownGrid",typeof(Grid)); go.transform.SetParent(world,false);
    UnityEditor.Undo.RegisterCreatedObjectUndo(go,"Create isolated town grid"); town=go.transform;
}
town.position=origin;
foreach (string name in new[]{"Ground_Tilemap","Collision_Tilemap","Decoration_Tilemap"})
    if(town.Find(name)==null)
    {
        var go=new GameObject(name,typeof(UnityEngine.Tilemaps.Tilemap),typeof(UnityEngine.Tilemaps.TilemapRenderer));
        go.transform.SetParent(town,false);
        var sourceRenderer=originalGrid.Find(name).GetComponent<UnityEngine.Tilemaps.TilemapRenderer>();
        var renderer=go.GetComponent<UnityEngine.Tilemaps.TilemapRenderer>();
        renderer.sharedMaterial=sourceRenderer.sharedMaterial;renderer.sortingOrder=sourceRenderer.sortingOrder;renderer.sortingLayerID=sourceRenderer.sortingLayerID;
        go.layer=originalGrid.Find(name).gameObject.layer;
        if(name=="Collision_Tilemap")go.AddComponent<UnityEngine.Tilemaps.TilemapCollider2D>();
    }
var ground=town.Find("Ground_Tilemap").GetComponent<UnityEngine.Tilemaps.Tilemap>();
var collision=town.Find("Collision_Tilemap").GetComponent<UnityEngine.Tilemaps.Tilemap>();
var decoration=town.Find("Decoration_Tilemap").GetComponent<UnityEngine.Tilemaps.Tilemap>();
UnityEditor.Undo.RecordObjects(new UnityEngine.Object[] { ground, collision, decoration }, "Build adventurer village");
var sprites = new System.Collections.Generic.Dictionary<string, Sprite>();
foreach (var asset in UnityEditor.AssetDatabase.LoadAllAssetsAtPath("Assets/Gif/Super_Retro_Collection/Resources/Environments/original_atlas.png"))
{
    var sp = asset as Sprite;
    if (sp != null && sp.rect.width == 16 && sp.rect.height == 16)
        sprites[((int)sp.rect.x) + ":" + (1280 - (int)sp.rect.y - 16)] = sp;
}
var cache = new System.Collections.Generic.Dictionary<string, UnityEngine.Tilemaps.TileBase>();
System.Func<int, int, UnityEngine.Tilemaps.TileBase> tileAt = (sx, sy) =>
{
    string key = sx + ":" + sy;
    UnityEngine.Tilemaps.TileBase value;
    if (cache.TryGetValue(key, out value)) return value;
    Sprite sp;
    value = sprites.TryGetValue(key, out sp) ? UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Tilemaps.Tile>(
        "Assets/Gif/Super_Retro_Collection/Resources/Environments/TilePalette/Tiles/" + sp.name + ".asset") : null;
    cache[key] = value;
    return value;
};
if (!UnityEditor.AssetDatabase.IsValidFolder("Assets/Data/Town")) UnityEditor.AssetDatabase.CreateFolder("Assets/Data", "Town");
var blocker = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Tilemaps.Tile>("Assets/Data/Town/TownSolidBlocker.asset");
if (blocker == null)
{
    blocker = ScriptableObject.CreateInstance<UnityEngine.Tilemaps.Tile>();
    blocker.colliderType = UnityEngine.Tilemaps.Tile.ColliderType.Grid;
    blocker.color = Color.clear;
    UnityEditor.AssetDatabase.CreateAsset(blocker, "Assets/Data/Town/TownSolidBlocker.asset");
}
var groundTiles = new UnityEngine.Tilemaps.TileBase[region.size.x * region.size.y];
var collisionTiles = new UnityEngine.Tilemaps.TileBase[groundTiles.Length];
var decorTiles = new UnityEngine.Tilemaps.TileBase[groundTiles.Length];
var road = new bool[groundTiles.Length];
System.Func<int, int, int> index = (x, y) => (y - region.yMin) * region.size.x + x - region.xMin;
System.Func<int, int, bool> inside = (x, y) => x >= region.xMin && x < region.xMax && y >= region.yMin && y < region.yMax;
for (int i = 0; i < groundTiles.Length; i++) groundTiles[i] = tileAt(288, 448);
System.Action<int, int, int, int> roadRect = (x, y, w, h) =>
{
    for (int cy = y; cy < y + h; cy++) for (int cx = x; cx < x + w; cx++) if (inside(cx, cy)) road[index(cx, cy)] = true;
};
roadRect(-4, -24, 5, 26);                 // restaurant / south gate
roadRect(-29, -9, 58, 5);                // main market street
roadRect(-20, -6, 5, 13);                // workshop approach
roadRect(14, -6, 10, 7);                 // market forecourt
roadRect(17, -6, 4, 12);
roadRect(-23, 10, 49, 3);                // quieter residential loop
roadRect(-23, -5, 3, 18);
roadRect(19, -5, 3, 18);
roadRect(24, -6, 5, 23);                 // dungeon approach
roadRect(-27, -22, 18, 3);               // pond promenade
roadRect(-27, -22, 3, 13);
roadRect(-12, -22, 3, 13);
roadRect(-26, -12, 17, 3);
roadRect(-20, -10, 4, 3);
roadRect(8, -18, 3, 12);                 // garden path
roadRect(-1, -18, 12, 3);
System.Func<int, int, bool> isRoad = (x, y) => inside(x, y) && road[index(x, y)];
for (int y = region.yMin; y < region.yMax; y++) for (int x = region.xMin; x < region.xMax; x++)
{
    if (!isRoad(x, y)) continue;
    int tx = !isRoad(x - 1, y) ? 0 : !isRoad(x + 1, y) ? 2 : 1;
    int ty = !isRoad(x, y + 1) ? 0 : !isRoad(x, y - 1) ? 2 : 1;
    groundTiles[index(x, y)] = tileAt(368 + tx * 16, 384 + ty * 16);
}
System.Action<int, int, int, int, int, int> groundPanel = (sx, sy, x, y, w, h) =>
{
    for (int cy = 0; cy < h; cy++) for (int cx = 0; cx < w; cx++)
    {
        int tx = cx == 0 ? 0 : cx == w - 1 ? 2 : 1;
        int ty = cy == h - 1 ? 0 : cy == 0 ? 2 : 1;
        if (inside(x + cx, y + cy)) groundTiles[index(x + cx, y + cy)] = tileAt(sx + tx * 16, sy + ty * 16);
    }
};
groundPanel(464, 384, -8, -11, 17, 9);    // light-stone square
groundPanel(272, 384, -7, -1, 13, 9);     // restaurant estate, room for exterior growth
groundPanel(272, 384, 12, -20, 11, 8);    // warm garden soil
System.Action<UnityEngine.Tilemaps.TileBase[], int, int, int, int, int, int> stamp = (target, sx, sy, x, y, w, h) =>
{
    for (int cy = 0; cy < h; cy++) for (int cx = 0; cx < w; cx++)
    {
        int dx = x + cx, dy = y + h - 1 - cy;
        var t = tileAt(sx + cx * 16, sy + cy * 16);
        if (inside(dx, dy) && t != null) target[index(dx, dy)] = t;
    }
};
// Authored complete buildings, stalls and props; no arbitrary chopped sprite pieces.
stamp(collisionTiles, 1296, 112, -19, 6, 4, 3);  // workshop
stamp(collisionTiles, 1296, 16, -24, 15, 4, 3);  // complete red-roof inn
stamp(collisionTiles, 1440, 112, 15, 15, 5, 4);  // cottage
stamp(collisionTiles, 1360, 176, -3, 16, 5, 4);  // northern residence
stamp(collisionTiles, 1296, 160, 16, 5, 4, 3);   // market store
stamp(collisionTiles, 1296, 272, 13, -3, 3, 4);  // green stall
stamp(collisionTiles, 1360, 272, 21, -3, 4, 4);  // orange stall
stamp(collisionTiles, 1552, 448, 12, -5, 2, 2);  // produce crates
stamp(collisionTiles, 1552, 448, 25, -3, 2, 2);
stamp(collisionTiles, 1632, 480, -23, -10, 3, 1); // park bench
stamp(collisionTiles, 1632, 480, -16, -23, 3, 1);
stamp(collisionTiles, 1552, 480, 3, -12, 2, 2);   // plaza bench
stamp(collisionTiles, 1632, 480, 3, -3, 3, 1);
stamp(collisionTiles, 784, 784, 3, -7, 3, 3);     // stone well, right of through-route
// Rounded animated pond, with a separate invisible Grid-collider tile on Collision_Tilemap.
var water = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Tilemaps.TileBase>(
    "Assets/Gif/Super_Retro_Collection/Resources/Environments/TilePalette/Autotiles/root/animated/New FangAuto Tile 11.asset");
int waterCells = 0;
for (int y = -19; y <= -14; y++) for (int x = -23; x <= -14; x++)
{
    float nx = (x + 18.5f) / 5f, ny = (y + 16.5f) / 3.4f;
    if (nx * nx + ny * ny > 1) continue;
    groundTiles[index(x, y)] = water;
    collisionTiles[index(x, y)] = blocker;
    waterCells++;
}
// Forest boundary: complete 3x3 trees keep all art inside the layout.
for (int x = -33; x < 31; x += 3)
{
    stamp(collisionTiles, 368, 16, x, 24, 3, 3);
    stamp(collisionTiles, 416, 16, x, -26, 3, 3);
}
for (int y = -23; y < 24; y += 3)
{
    stamp(collisionTiles, 416, 16, -34, y, 3, 3);
    stamp(collisionTiles, 368, 16, 31, y, 3, 3);
}
var trees = new[]{new Vector2Int(-28,17),new Vector2Int(-16,18),new Vector2Int(-11,14),new Vector2Int(6,18),new Vector2Int(24,20),new Vector2Int(-29,2),new Vector2Int(-26,-5),new Vector2Int(8,4),new Vector2Int(10,14),new Vector2Int(26,-17),new Vector2Int(24,-23),new Vector2Int(-6,-22),new Vector2Int(-30,-18)};
foreach (var p in trees) stamp(collisionTiles, 368, 16, p.x, p.y, 3, 3);
for(int x=-7;x<=4;x+=2)stamp(collisionTiles,304,64,x,9,2,1); // restaurant garden hedge
for(int x=-25;x<=-15;x+=2)stamp(collisionTiles,304,64,x,13,2,1);
collisionTiles[index(-23,13)]=null;collisionTiles[index(-22,13)]=null; // inn garden gate
for(int y=0;y<=6;y+=2) { stamp(decorTiles,272,144,-6,y,1,1);stamp(decorTiles,288,144,4,y,1,1); }
// Two distinct, preserved dungeon entrances get their own stone landings.
groundPanel(416, 384, 23, 12, 7, 7);
groundPanel(416, 384, 23, 3, 7, 7);
stamp(collisionTiles, 304, 64, 23, 18, 2, 1);
stamp(collisionTiles, 304, 64, 28, 18, 2, 1);
stamp(collisionTiles, 544, 48, 28, 10, 3, 3); // blue dungeon tree
// Keep important pedestrian routes clear; scatter low decoration only on grass.
for (int y = -23; y < 24; y++) for (int x = -30; x < 30; x++)
{
    int hash = Mathf.Abs(x * 73856093 ^ y * 19349663);
    if (hash % 31 != 0 || isRoad(x, y) || collisionTiles[index(x,y)] != null || (x >= -8 && x <= 8 && y >= -12 && y <= 9)) continue;
    if (x >= -24 && x <= -13 && y >= -20 && y <= -13) continue;
    decorTiles[index(x,y)] = tileAt(272 + (hash % 4) * 16, 144);
}
for (int y = -19; y <= -14; y += 2) for (int x = 13; x <= 21; x += 2)
    stamp(decorTiles, 272 + ((x + y + 40) % 4) * 16, 144, x, y, 1, 1);
foreach (var pair in preserved) collisionTiles[index(pair.Key.x, pair.Key.y)] = pair.Value;
ground.SetTilesBlock(region, groundTiles);
collision.SetTilesBlock(region, collisionTiles);
decoration.SetTilesBlock(region, decorTiles);
// Boundary collision sits OUTSIDE the visible trees, so trunks and foliage are not cut off.
for(int x=region.xMin-1;x<=region.xMax;x++){collision.SetTile(new Vector3Int(x,region.yMin-1,0),blocker);collision.SetTile(new Vector3Int(x,region.yMax,0),blocker);}
for(int y=region.yMin-1;y<=region.yMax;y++){collision.SetTile(new Vector3Int(region.xMin-1,y,0),blocker);collision.SetTile(new Vector3Int(region.xMax,y,0),blocker);}
foreach (var map in new[]{ground, collision, decoration}) { map.RefreshAllTiles(); UnityEditor.EditorUtility.SetDirty(map); }
var collider = collision.GetComponent<UnityEngine.Tilemaps.TilemapCollider2D>();
if (collider != null) collider.ProcessTilemapChanges();
foreach(var originalCollider in originalGrid.GetComponentsInChildren<UnityEngine.Tilemaps.TilemapCollider2D>(true)) originalCollider.ProcessTilemapChanges();
foreach(var composite in originalGrid.GetComponentsInChildren<CompositeCollider2D>(true)) composite.GenerateGeometry();
Physics2D.SyncTransforms();
// Reuse the existing signs' Korean font. New map labels are grouped, not mixed into gameplay managers.
var oldLabels = world.Find("TownLandmarks");
if (oldLabels != null) UnityEditor.Undo.DestroyObjectImmediate(oldLabels.gameObject);
var labelRoot = new GameObject("TownLandmarks");
labelRoot.transform.SetParent(world, false);
labelRoot.transform.position=origin;
UnityEditor.Undo.RegisterCreatedObjectUndo(labelRoot, "Create town landmarks");
var sample = GameObject.Find("Characters/StoreStaff/Management NPC").GetComponentInChildren<TMPro.TextMeshPro>(true);
System.Action<string,string,Vector2> label = (name, value, pos) =>
{
    var go = new GameObject(name, typeof(RectTransform), typeof(TMPro.TextMeshPro));
    go.transform.SetParent(labelRoot.transform, false); go.transform.position = origin+new Vector3(pos.x, pos.y, -0.1f);
    var text = go.GetComponent<TMPro.TextMeshPro>(); text.font = sample.font; text.text = value; text.fontSize = 3.4f;
    text.fontSharedMaterial = sample.fontSharedMaterial;
    text.alignment = TMPro.TextAlignmentOptions.Center; text.color = new Color(1f,0.94f,0.77f);
    text.rectTransform.sizeDelta = new Vector2(14,1.8f);
    text.GetComponent<MeshRenderer>().sortingOrder = 20;
};
label("Restaurant", "모험가의 식당", new Vector2(-1.5f,7.8f));
label("Square", "모험가 광장", new Vector2(-1.5f,-3.5f));
label("Workshop", "가게 확장 · 조리 도구 강화", new Vector2(-15,10.5f));
label("Market", "식료품 시장 · 준비 중", new Vector2(18.5f,9));
label("Inn", "여행자의 쉼터", new Vector2(-21.5f,19.5f));
label("Garden", "작은 꽃밭", new Vector2(17.5f,-11));
label("Pond", "달빛 연못", new Vector2(-18.5f,-11.5f));
label("Gate", "마을 입구", new Vector2(-1.5f,-22));
System.Action<Transform,Vector3> move = (t,p) => { UnityEditor.Undo.RecordObject(t,"Arrange village landmarks"); t.position=p; };
move(GameObject.Find("Characters/StoreStaff/Management NPC").transform,origin+new Vector3(-17.2f,4.2f,0));
move(GameObject.Find("Characters/StoreStaff/Cooking Tool Upgrade NPC").transform,origin+new Vector3(-13.2f,4.2f,0));
move(GameObject.Find("World/Area/House/Door_Out").transform,origin+new Vector3(-2.51f,1f,0));
move(GameObject.Find("World/Store/StoreSign").transform,origin);
var cave1 = GameObject.Find("World/Area/CaveEnter").transform;
move(cave1,origin+new Vector3(26.5f,14.5f,0));
var cave2 = GameObject.Find("World/KimMingyuCaveAndStage/CaveEnter").transform;
move(cave2,origin+new Vector3(26.5f,6.5f,0));
var returnPoint = GameObject.Find("World/Area/VillageReturn");
if (returnPoint != null) move(returnPoint.transform,origin+new Vector3(23.5f,14.5f,0));
label("Dungeon1", "옛 동굴 입구", new Vector2(26.5f,17));
label("Dungeon2", "던전 탐험로", new Vector2(26.5f,9));
var duplicateLabel = cave1.Find("PortalLabel");
if (duplicateLabel != null) { UnityEditor.Undo.RecordObject(duplicateLabel.gameObject,"Use village portal sign"); duplicateLabel.gameObject.SetActive(false); }
// Keep the old outdoor test enemy recoverable, but out of the non-combat village.
var entity = world.Find("Entity");
if (entity != null) foreach (var enemy in entity.GetComponentsInChildren<Enemy>(true))
    if (Mathf.Abs(enemy.transform.position.x)<34 && Mathf.Abs(enemy.transform.position.y)<28) { UnityEditor.Undo.RecordObject(enemy.gameObject,"Keep village safe"); enemy.gameObject.SetActive(false); }
move(GameObject.Find("Characters/Player").transform,origin+new Vector3(-2.5f,-5.5f,0));
var sv = UnityEditor.SceneView.lastActiveSceneView;
if (sv != null) { sv.in2DMode=true; sv.LookAt(origin,Quaternion.identity,28,true); sv.Repaint(); }
UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
return new{saved=!scene.isDirty,region=region.ToString(),preservedRestaurantTiles=preserved.Count,waterCells=waterCells,reusedTileTypes=cache.Count};
