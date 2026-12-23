using System;
using System.Collections.Generic;

namespace ZedAutoPickup;

// In a single-player RV interior the game sleeps exterior drops outside the
// player's view. A sleeping object alone is never authority to take an item.
// Require the currently streamed chunk's live AND saved ground references.
internal sealed class ExteriorGround
{
    static readonly Type Map=R.Find("MapController","Assembly-CSharp");
    readonly object map,coord,area,store;
    readonly object actor;
    readonly float radius;
    internal readonly object Entities,Records;
    ExteriorGround(object map,object coord,object area,object actor,float radius)
    {
        this.map=map;this.coord=coord;this.area=area;this.actor=actor;this.radius=radius;
        store=R.Opt(area,"chunkData");
        Entities=R.Opt(store,"groundItemList");
        Records=R.Opt(store,"groundItemdataList");
    }
    static bool Stable(object map,object coord)
    {
        // IsChunkCoordinateLoading stays true for ready, active terrain in 3.2.6.
        // Ask the map to confirm readiness AND the precise active chunk instance.
        return R.Call(map,"IsChunkCoordinateActive",coord) is true &&
            R.Call(map,"IsChunkReady",coord) is true &&
            R.Call(map,"IsChunkAwaitingDeactivation",coord) is false &&
            R.Call(map,"IsChunkInstanceTearingDown",coord) is false;
    }
    internal static IEnumerable<ExteriorGround> Loaded(object actor,Point center,float radius)
    {
        var map=R.Opt(Map,"instance");
        if(map==null || !Game.Exists(Map,"GetChunkCoordinateByPosition",1) ||
            !Game.Exists(Map,"GetChunkByCoordinate",1) || !Game.Exists(Map,"IsChunkCoordinateActive",1) ||
            !Game.Exists(Map,"IsChunkReady",1) || !Game.Exists(Map,"IsChunkStillActive",2) ||
            !Game.Exists(Map,"IsChunkAwaitingDeactivation",1) ||
            !Game.Exists(Map,"IsChunkInstanceTearingDown",1))yield break;
        var cell=R.Fn(Map,"GetChunkCoordinateByPosition",1);
        var vector=cell.GetParameters()[0].ParameterType;
        var seen=new HashSet<object>();
        // A car can straddle a boundary. Even the largest allowed radius is
        // smaller than one terrain chunk. Never request activation of a chunk.
        for(int i=0;i<5;i++)
        {
            var x=i==0?center.X:center.X+((i-1)%2==0?-radius:radius);
            var y=i==0?center.Y:center.Y+(i<=2?-radius:radius);
            var coord=cell.Invoke(map,new[]{Activator.CreateInstance(vector,x,y)});
            if(coord==null || !seen.Add(coord) || !Stable(map,coord))continue;
            var area=R.Call(map,"GetChunkByCoordinate",coord);
            if(R.Opt(area,"initCompleted") is not true)continue;
            var chunk=new ExteriorGround(map,coord,area,actor,radius);
            if(chunk.Entities!=null && chunk.Records!=null && R.Call(map,"IsChunkStillActive",chunk.store,area) is true)
                yield return chunk;
        }
    }
    internal bool Current()=>R.Same(map,R.Opt(Map,"instance")) && Stable(map,coord) &&
        R.Same(area,R.Call(map,"GetChunkByCoordinate",coord)) && R.Opt(area,"initCompleted") is true &&
        R.Same(store,R.Opt(area,"chunkData")) && R.Call(map,"IsChunkStillActive",store,area) is true &&
        R.Same(Entities,R.Opt(store,"groundItemList")) &&
        R.Same(Records,R.Opt(store,"groundItemdataList"));
    internal bool HasEntity(object drop)=>Transfer.Contains(Entities,drop);
    internal bool HasRecord(object data)=>Transfer.Contains(Records,data);
    internal bool Matches(Game g,object drop,object item,object box)
    {
        var cabin=Plugin.ResolveCabin();
        if(g.Online || cabin==null || cabin.Transition || !cabin.Inside || !R.Same(cabin.Current,actor) ||
           !g.Loaded(actor) || !R.Same(box,R.Opt(R.Opt(actor,"vehicleData"),"inventoryData")) ||
           R.Opt(box,"isLocked") is not false || cabin.Busy(box) || !Current())return false;
        var obj=R.Opt(drop,"gameObject");
        if(R.Opt(obj,"activeSelf") is not false || R.Opt(obj,"activeInHierarchy") is not false ||
            R.Opt(drop,"isStandHidden") is true || !R.Same(item,R.Opt(drop,"itemData")) ||
            !HasEntity(drop) || !HasRecord(item))return false;
        return new Point(Point.Origin(actor,true)).Distance(Point.Position(drop))<=radius;
    }
}
