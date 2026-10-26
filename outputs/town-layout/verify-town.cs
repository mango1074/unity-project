var root=GameObject.Find("World/TownGrid");
if(root==null)throw new System.Exception("Town grid missing");
var map=root.transform.Find("Collision_Tilemap").GetComponent<UnityEngine.Tilemaps.Tilemap>();
var collider=map.GetComponent<UnityEngine.Tilemaps.TilemapCollider2D>();
collider.ProcessTilemapChanges();Physics2D.SyncTransforms();
var routes=new[]{
    new[]{new Vector2(48.5f,-22.5f),new Vector2(47.5f,-5.5f)},
    new[]{new Vector2(47.5f,-5.5f),new Vector2(47.49f,0f)},
    new[]{new Vector2(47.5f,-5.5f),new Vector2(68f,-3.8f)},
    new[]{new Vector2(47.5f,-5.5f),new Vector2(32.8f,3f)},
    new[]{new Vector2(47.5f,-5.5f),new Vector2(36.8f,3f)},
    new[]{new Vector2(47.5f,-5.5f),new Vector2(31.5f,-11f)},
    new[]{new Vector2(47.5f,-5.5f),new Vector2(60f,-16f)},
    new[]{new Vector2(47.5f,-5.5f),new Vector2(76.5f,14.5f)},
    new[]{new Vector2(47.5f,-5.5f),new Vector2(76.5f,6.5f)}
};
var names=new[]{"entrance to square","restaurant","market","management NPC","tool upgrade NPC","pond promenade","garden","old cave","dungeon"};
var report=new System.Collections.Generic.List<object>();
int failed=0;
for(int i=0;i<routes.Length;i++)
{
    System.Collections.Generic.List<Vector2> path;
    bool found=CustomerGridPathfinder2D.TryFindPath(routes[i][0],routes[i][1],out path);
    if(!found)failed++;
    report.Add(new{name=names[i],found=found,points=path.Count});
}
bool waterBlocked=collider.OverlapPoint(new Vector2(31.5f,-16.5f));
bool squareClear=!collider.OverlapPoint(new Vector2(47.5f,-5.5f));
return new{routes=report,failedRoutes=failed,waterBlocked=waterBlocked,squareClear=squareClear};
