using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace ZedAutoPickup;

// Read generated loot directly. Never open a loot panel, mark a body as
// consumed, or regenerate a non-null inventory (even if it is empty).
internal sealed class Corpses
{
    readonly Game g;
    readonly Type terrain=R.Find("TerrainObject_Corpse","Assembly-CSharp");
    readonly Type character=R.Find("CharacterLootObject","Assembly-CSharp");
    readonly Type heap=R.Find("TerrainObject_HordeCorpseHeap","Assembly-CSharp");
    readonly Type pile=R.Find("TerrainObject_CorpsePile","Assembly-CSharp");
    readonly Type monsters=R.Find("MonsterManager","Assembly-CSharp");
    readonly Type chunks=R.Find("ChunkData","Assembly-CSharp");
    readonly Type characters=R.Find("BasicCharacterController","Assembly-CSharp");
    readonly Type vector=R.Find("UnityEngine.Vector2","UnityEngine.CoreModule");
    readonly Type corpseSync=R.Find("ZedZone.Net.NetCorpseSync","Assembly-CSharp");
    Type containers => g.Containers;
    Type shared => g.Shared;
    readonly HashSet<long> generated=new(),seen=new();
    readonly List<(object body,bool isTerrain,float distance)> nearby=new();
    int terrainIndex,characterIndex;
    float next;
    bool stopped;

    internal Corpses(Game game){g=game;}
    internal void Reset()
    {
        generated.Clear();seen.Clear();nearby.Clear();terrainIndex=characterIndex=0;next=0;stopped=false;
    }
    static long Id(object o) => R.Opt(o,"Pointer") is IntPtr p && p!=IntPtr.Zero
        ? p.ToInt64() : RuntimeHelpers.GetHashCode(o);
    static bool Human(int id) => id<=0 || id is 200 or 201 or 202;
    static bool Zombie(object attr,out int id)
    {
        id=Convert.ToInt32(R.Opt(attr,"monsterId"));
        return !Human(id) && R.Opt(attr,"isAnimal") is false &&
            R.Opt(attr,"monsterSpeciesType")?.ToString()=="Zombie";
    }
    static bool Protected(object o)
    {
        if(R.Opt(o,"isPlayerBuilt") is true || R.Opt(o,"isPlayer") is true ||
            R.Opt(o,"playerPlaced") is true || R.Opt(o,"isPlayerInventory") is true ||
            R.Opt(o,"isLocked") is true)return true;
        var owner=R.Opt(o,"ownerId")?.ToString();
        return !string.IsNullOrEmpty(owner) && owner!="0" && owner!="-1";
    }
    static bool HasComponent(object body,Type t) => t!=null &&
        (t.IsInstanceOfType(body) || R.Component(R.Get(body,"gameObject"),"GetComponent",t)!=null);
    bool MonsterBody(object body,object data,bool isTerrain,out int id)
    {
        id=-1;
        if(data==null || Protected(body) || R.Opt(body,"IsConsumed") is not false ||
            HasComponent(body,heap) || HasComponent(body,pile))return false;
        var record=isTerrain?data:R.Opt(body,"corpseTerrainObjectDataTemp");
        if(record!=null && (Protected(record) || (Game.Exists(chunks,"IsPlayerCorpse",1) &&
            R.Call(chunks,"IsPlayerCorpse",record) is true)))return false;
        if(!isTerrain)return Zombie(R.Opt(body,"attr"),out id);
        if(HasComponent(body,character))return false; // inspect the character component separately
        if(!int.TryParse(R.Call(data,"GetProperty",0)?.ToString(),NumberStyles.Integer,
            CultureInfo.InvariantCulture,out id) || Human(id))return false;
        var mm=R.Opt(monsters,"instance");
        if(mm==null)return false;
        var definition=R.Call(mm,"GetMonsterAttrById",id);
        return Zombie(definition,out int actual) && actual==id;
    }
    object Vector2(object position)
    {
        var point=new Point(position);
        return Activator.CreateInstance(vector,point.X,point.Y);
    }
    bool Reachable(object actor,bool rv,object body,object data,float radius,object walls)
    {
        if(!Game.Active(body) || R.Opt(body,"IsConsumed") is not false ||
            R.Opt(body,"IsConsumedOrFading") is true || R.Opt(body,"IsBurning") is true ||
            R.Opt(body,"IsLifted") is true)return false;
        var z=R.Opt(R.Opt(actor,rv?"vehicleData":"characterData"),"zLevel");
        var layer=R.Opt(data,"zLayer")??R.Opt(data,"zLevel")??R.Opt(R.Opt(data,"characterData"),"zLevel");
        if(z==null || layer==null || Convert.ToInt32(z)==sbyte.MinValue ||
           Convert.ToInt32(z)!=Convert.ToInt32(layer))return false;
        var vz=R.Opt(actor,rv?"ZLevel":"standVz");
        if(vz!=null && R.Opt(body,"standVz") is object floor && Game.Exists(g.Voxel,"IsSameLevel",2) &&
            R.Call(g.Voxel,"IsSameLevel",Convert.ToInt32(vz),Convert.ToInt32(floor)) is not true)return false;
        var origin=Point.Origin(actor,rv);
        var root=R.Get(body,"transform");
        var target=R.Get(root,"position");
        if(!(new Point(origin).Distance(new Point(target))<=radius) ||
            (walls!=null && Scanner.Separated(g,walls,origin,target)))return false;
        return !Game.Exists(characters,"IsMeleeOccluded",3) ||
            R.Call(characters,"IsMeleeOccluded",Vector2(origin),Vector2(target),root) is false;
    }
    void Collect(object list,bool isTerrain,Point center,float radius,ref int cursor)
    {
        if(list==null)return;
        int count=Game.Count(list);
        for(int i=0;i<Math.Min(192,count);i++)
        {
            if(cursor>=count)cursor=0;
            var body=Game.At(list,cursor++);
            if(!Game.Active(body))continue;
            float d=center.Distance(Point.Position(body));
            if(d<=radius)nearby.Add((body,isTerrain,d));
        }
    }
    // A host must have a valid native shared-inventory key before any mutation.
    // An unrecognised online body is left for the normal interaction.
    string NetworkKey(object body,bool isTerrain,int id)
    {
        if(!Game.Exists(shared,"HostNotifyChanged",1) || containers==null)return null;
        if(R.Has(shared,"instance") && R.Get(shared,"instance")==null)return null;
        int pid=Convert.ToInt32(R.Get(R.Get(g.Net,"instance"),"localPlayerId"));
        string key;
        if(isTerrain)
        {
            if(Game.Exists(containers,"HostIsContainerBusy",1) &&
                R.Call(containers,"HostIsContainerBusy",body) is true)return null;
            key=(string)R.Call(containers,"GetContainerKey",body);
        }
        else
        {
            if(corpseSync==null || R.Call(corpseSync,"HostIsCorpseViewedByOthers",body,pid) is true)return null;
            key=(string)R.Call(corpseSync,"TryGetCorpseLockKey",body);
        }
        if(string.IsNullOrEmpty(key))return null;
        if(Game.Exists(shared,"HostHasPendingTransfers",1) && R.Call(shared,"HostHasPendingTransfers",key) is true)
            return null;
        if(Game.Exists(containers,"HostIsCorpseLockedByOther",5))
        {
            var sync=R.Get(containers,"instance");
            if(sync==null || id<0)return null;
            var pos=isTerrain?Vector2(R.Get(R.Get(body,"transform"),"position")):
                R.Call(corpseSync,"ResolveCorpsePosition",body);
            int z=Convert.ToInt32(isTerrain?R.Get(R.Get(body,"objectData"),"zLayer"):R.Get(body,"zLevel"));
            if(R.Call(sync,"HostIsCorpseLockedByOther",key,pos,z,id,pid) is not false)return null;
        }
        return key;
    }
    bool ValidDestination(object actor,object trunk)
    {
        if(!g.CanCollect)return false;
        if(trunk==null)return R.Same(actor,g.Player) && g.Alive(actor) &&
            R.Opt(actor,"drivingVehicle")==null && R.Opt(actor,"isDriving") is false;
        return g.Loaded(actor) && R.Opt(trunk,"isLocked") is false &&
            R.Same(trunk,R.Opt(R.Opt(actor,"vehicleData"),"inventoryData"));
    }
    void Search(object actor,object trunk,Profile profile)
    {
        var center=new Point(Point.Origin(actor,trunk!=null));
        if(!center.Valid || !ValidDestination(actor,trunk))return;
        bool rv=trunk!=null;
        float remaining=rv?0:R.Num(R.Get(actor,"characterData"),"maxCarryWeight")-R.Num(actor,"totalLoadWeight");
        if(!rv && (!float.IsFinite(remaining) || remaining<0))return;
        Collect(R.Get(terrain,"ActiveCorpses"),true,center,profile.Radius,ref terrainIndex);
        Collect(R.Get(character,"ActiveLootObjects"),false,center,profile.Radius,ref characterIndex);
        if(nearby.Count==0)return;
        nearby.Sort((a,b)=>a.distance.CompareTo(b.distance));
        var walls=R.Call(g.Nearby,"GetEnterableContainerList");
        var im=R.Get(g.Manager,"instance");
        if(im==null)return;
        int tries=0,rolls=0,taken=0;
        foreach(var (body,isTerrain,_) in nearby)
        {
            if(tries>=4 || !ValidDestination(actor,trunk))break;
            var data=isTerrain?R.Opt(body,"objectData"):body;
            if(!Reachable(actor,rv,body,data,profile.Radius,walls) || !MonsterBody(body,data,isTerrain,out int monsterId))continue;
            string key=g.Online?NetworkKey(body,isTerrain,monsterId):null;
            if(g.Online && string.IsNullOrEmpty(key))continue;
            var inv=R.Get(data,"inventoryData");
            bool changed=false;
            try
            {
                if(inv==null && isTerrain && rolls<4 && R.Opt(body,"isCorpseInspected") is not true)
                {
                    float chance=R.Num(body,"generateLootFloat");
                    if(!float.IsFinite(chance) || chance<0 || !generated.Add(Id(data)))continue;
                    rolls++;
                    changed=true;
                    R.Call(body,"GenerateLootItems",chance);
                    if(!R.Same(data,R.Opt(body,"objectData")))continue;
                    inv=R.Get(data,"inventoryData");
                }
                if(inv==null || !seen.Add(Id(inv)) || R.Opt(inv,"isLocked") is not false ||
                    Protected(inv) || R.Same(inv,trunk) ||
                    R.Same(inv,R.Opt(R.Opt(g.Player,"characterData"),"inventoryData")))continue;
                if(g.Online && Game.Exists(shared,"HostHasRemoteViewersOfInventory",1) &&
                    R.Call(shared,"HostHasRemoteViewersOfInventory",inv) is true)continue;
                if(changed && R.Opt(inv,"inspected") is false)R.Set(inv,"inspected",true);
                var list=R.Get(inv,"itemList");
                if(list==null)continue;
                for(int i=Game.Count(list)-1;i>=0 && tries<4;i--)
                {
                    if(!ValidDestination(actor,trunk) || !R.Same(inv,R.Opt(data,"inventoryData")) ||
                        (isTerrain && !R.Same(data,R.Opt(body,"objectData"))) || Protected(inv))break;
                    if(i>=Game.Count(list))continue;
                    var item=Game.At(list,i);
                    if(item==null || R.Opt(item,"deployedFlag") is true)continue;
                    int id=Convert.ToInt32(R.Get(item,"itemId"));
                    float qty=R.Num(item,"itemNumberFloat");
                    if(id<0 || !float.IsFinite(qty) || qty<0.0001f)continue;
                    var attr=R.Call(im,"GetItemAttrById",id);
                    if(!profile.Match(id,attr) || (R.Opt(attr,"itemId") is object actual && Convert.ToInt32(actual)!=id) ||
                        R.Call(g.Inventory,"IsUnsavableLiquidItem",item) is true ||
                        R.Call(g.Nearby,"IsInjectedTurretShellItem",item) is true)continue;
                    float weight=rv?0:Convert.ToSingle(R.Call(item,"GetItemTotalWeight"));
                    if(!float.IsFinite(weight) || weight<0 || weight>remaining)continue;
                    if(!Reachable(actor,rv,body,data,profile.Radius,walls))break;
                    tries++;
                    try
                    {
                        if(!Transfer.FromCorpse(g,actor,trunk,inv,item,attr))continue;
                    }
                    catch
                    {
                        // A native callback can throw after committing removal.
                        changed=true;
                        throw;
                    }
                    changed=true;taken++;remaining-=weight;
                }
            }
            finally
            {
                if(changed && key!=null)R.Call(shared,"HostNotifyChanged",key);
            }
        }
        if(taken>0 && Game.Exists(g.Controller,"RefreshInventoryPanels",0))R.Call(g.GC,"RefreshInventoryPanels");
    }
    internal void Scan(object actor,object trunk,Profile profile)
    {
        if(stopped || profile.Empty || !g.CanCollect || g.Now<next)return;
        next=g.Now+0.6f;
        try{Search(actor,trunk,profile);}
        catch(Exception ex)
        {
            stopped=true;
            Plugin.DebugLog("尸体拾取已停止，避免重复处理。"+ex);
        }
        finally{nearby.Clear();seen.Clear();}
    }
}
