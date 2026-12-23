using System;
using System.Collections.Generic;
using System.Linq;

namespace ZedAutoPickup;

internal sealed class Scanner
{
    readonly Game g;
    readonly Dictionary<IntPtr,float> cooldown=new();
    readonly List<(object basic,object data,float distance,IntPtr ptr,ExteriorGround exterior)> nearby=new();
    int cursor,exteriorCursor;
    float warnedAt=-100,pruneAt;
    public Scanner(Game game){g=game;}
    internal void Reset(){cursor=exteriorCursor=0;cooldown.Clear();nearby.Clear();warnedAt=-100;pruneAt=0;}
    bool SameLevel(object actor,object basic,object data,bool rv)
    {
        object baseData=R.Opt(actor,rv?"vehicleData":"characterData");
        object a=R.Opt(baseData,"zLevel"), b=R.Opt(data,"zLevel");
        bool known=a!=null && b!=null && Convert.ToInt32(a)!=sbyte.MinValue && Convert.ToInt32(b)!=sbyte.MinValue;
        if(known && Convert.ToInt32(a)!=Convert.ToInt32(b))return false;
        object surface=R.Opt(actor,rv?"ZLevel":"standVz"), other=R.Opt(basic,"standVz");
        if(surface==null || other==null)return known;
        if(Convert.ToInt32(surface)==sbyte.MinValue || Convert.ToInt32(other)==sbyte.MinValue)return known;
        if(Game.Exists(g.Voxel,"IsSameLevel",2))
        {
            var f=R.Methods(g.Voxel,"IsSameLevel",2).FirstOrDefault(m=>m.IsStatic&&m.ReturnType==typeof(bool)
                && m.GetParameters().All(p=>p.ParameterType.IsPrimitive));
            if(f!=null)
            {
                var p=f.GetParameters();
                return f.Invoke(null,new[]{Convert.ChangeType(surface,p[0].ParameterType),
                    Convert.ChangeType(other,p[1].ParameterType)}) is true;
            }
        }
        return Convert.ToInt32(surface)==Convert.ToInt32(other);
    }
    object Definition(object basic,object data)
    {
        object id=R.Get(data,"itemId");
        object attr=R.Opt(basic,"itemAttr");
        var mgr=R.Opt(g.Manager,"instance");
        if(attr==null && mgr!=null)
        {
            if(Game.Exists(g.Manager,"FindItemAttrById",1))attr=R.Call(mgr,"FindItemAttrById",id);
            if(attr==null)attr=R.Call(mgr,"GetItemAttrById",id);
        }
        return attr!=null && R.Opt(attr,"itemId") is object actual &&
            Convert.ToInt32(actual)!=Convert.ToInt32(id)?null:attr;
    }
    internal static bool Separated(Game g,object walls,object origin,object target)
    {
        // Reflection cannot apply Unity's implicit Vector3 -> Vector2 conversion.
        foreach(var m in R.Methods(g.Nearby,"IsSeparatedByContainerWall",3))
        {
            var p=m.GetParameters();
            if(!m.IsStatic || m.ReturnType!=typeof(bool) || !p[0].ParameterType.IsInstanceOfType(walls))continue;
            var vector=p[1].ParameterType;
            if(p[2].ParameterType!=vector)continue;
            if(!vector.IsInstanceOfType(origin))
            {
                if(vector.FullName!="UnityEngine.Vector2")continue;
                var a=new Point(origin);
                var b=new Point(target);
                origin=Activator.CreateInstance(vector,a.X,a.Y);
                target=Activator.CreateInstance(vector,b.X,b.Y);
            }
            return m.Invoke(null,new[]{walls,origin,target}) is true;
        }
        throw new MissingMethodException("IsSeparatedByContainerWall");
    }
    bool Reserved(object basic,object data)
    {
        if(R.Get(basic,"stuckHost")!=null || R.Get(basic,"stuckFollower")!=null || R.Flag(data,"deployedFlag"))return true;
        if(R.Opt(basic,"initTime") is object created && g.Now-Convert.ToSingle(created)<0.55f)return true;
        if(g.Drop!=null && R.Opt(R.Component(R.Get(basic,"gameObject"),"GetComponent",g.Drop),"onGround") is false)return true;
        if(R.Call(g.Nearby,"IsInjectedTurretShellItem",data) is true)return true;
        if(R.Call(g.Inventory,"IsUnsavableLiquidItem",data) is true)return true;
        if(R.Opt(g.Pets,"groundItemClaims") is object claims && R.Call(claims,"ContainsKey",data) is true)return true;
        if(R.Opt(g.Pets,"activePets") is object pets)
            for(int i=0;i<Game.Count(pets);i++)
            {
                var pet=Game.At(pets,i);
                if(R.Same(R.Opt(pet,"pendingFoodItem"),basic) || R.Same(R.Opt(pet,"pendingToyItem"),basic) ||
                    R.Same(R.Opt(pet,"pendingFood"),data) || R.Same(R.Opt(pet,"pendingToy"),data))return true;
            }
        return false;
    }
    void Warn(string message)
    {
        if(g.Now-warnedAt<10)return;
        warnedAt=g.Now;
        g.Say(message);
    }
    internal void Scan(object actor,object trunk,Profile profile,bool inCabin=false)
    {
        bool rv=trunk!=null;
        var origin=Point.Origin(actor,rv);
        var center=new Point(origin);
        if(!center.Valid || !g.CanCollect)return;
        var list=g.Ground;
        int count=list==null?0:Game.Count(list);
        if(count==0 && !inCabin)return;
        float now=g.Now;
        if(now>=pruneAt)
        {
            foreach(var k in cooldown.Where(pair=>pair.Value<=now).Select(pair=>pair.Key).ToArray())cooldown.Remove(k);
            pruneAt=now+4;
        }
        // Bound the per-frame scan. Snapshot the candidates before native pickups
        // change the active list and re-check the source just before each write.
        nearby.Clear();
        int budget=Math.Min(384,count);
        for(int j=0;j<budget;j++)
        {
            if(cursor>=count)cursor=0;
            var basic=Game.At(list,cursor++);
            if(basic==null || R.Opt(basic,"Pointer") is not IntPtr ptr || ptr==IntPtr.Zero ||
                cooldown.TryGetValue(ptr,out float retry) && retry>now)continue;
            if(!Game.Active(basic))continue;
            var d=center.Distance(Point.Position(basic));
            if(d<=profile.Radius && R.Opt(basic,"itemData") is object data)nearby.Add((basic,data,d,ptr,null));
        }
        if(inCabin && rv && !g.Online)
        {
            foreach(var chunk in ExteriorGround.Loaded(actor,center,profile.Radius))
            {
                int size=Game.Count(chunk.Entities);
                for(int j=0;j<Math.Min(96,size);j++)
                {
                    var b=Game.At(chunk.Entities,(exteriorCursor+j)%size);
                    if(b==null || Game.Active(b) || R.Opt(b,"Pointer") is not IntPtr ptr || ptr==IntPtr.Zero ||
                       cooldown.TryGetValue(ptr,out float retry) && retry>now)continue;
                    var d=center.Distance(Point.Position(b));
                    if(d<=profile.Radius && R.Opt(b,"itemData") is object data)
                        nearby.Add((b,data,d,ptr,chunk));
                }
            }
            exteriorCursor=exteriorCursor>100000000?0:exteriorCursor+96;
        }
        if(nearby.Count==0)return;
        nearby.Sort((a,b)=>a.distance.CompareTo(b.distance));
        object walls=R.Call(g.Nearby,"GetEnterableContainerList");
        float remaining=rv?0:R.Num(R.Get(actor,"characterData"),"maxCarryWeight")-R.Num(actor,"totalLoadWeight");
        int tried=0,success=0;
        foreach(var row in nearby)
        {
            if(tried>=4 || !g.CanCollect)break;
            var basic=row.basic;var item=row.data;
            if(cooldown.TryGetValue(row.ptr,out float retry) && retry>now ||
                !R.Same(item,R.Opt(basic,"itemData")))continue;
            if(row.exterior==null ? !Game.Active(basic) : !row.exterior.Matches(g,basic,item,trunk))continue;
            int id=Convert.ToInt32(R.Get(item,"itemId"));
            float qty=R.Num(item,"itemNumberFloat");
            if(id<0 || !float.IsFinite(qty) || qty<0.0001f || !SameLevel(actor,basic,item,rv))continue;
            var attr=Definition(basic,item);
            if(!profile.Match(id,attr) || Reserved(basic,item))continue;
            if(walls!=null && Separated(g,walls,origin,R.Get(R.Get(basic,"transform"),"position")))continue;
            if(g.Online && g.Containers!=null && R.Call(g.Containers,"HostIsGroundItemViewedByOthers",item) is true)continue;
            if(rv)
            {
                if(!R.Same(trunk,R.Opt(R.Get(actor,"vehicleData"),"inventoryData")))break;
                tried++;
                cooldown[row.ptr]=now+2;
                if(new Transfer(g,trunk,basic,item,attr,exterior:row.exterior).Commit())success++;
                else Warn("车尾无法整组收下，物品留在原处");
            }
            else
            {
                float weight=Game.Exists(item.GetType(),"GetItemTotalWeight",0)
                    ? Convert.ToSingle(R.Call(item,"GetItemTotalWeight")):R.Num(attr,"weight")*qty;
                if(!float.IsFinite(weight) || weight<0 || !(remaining>=weight))
                {Warn("角色负重不足，跳过超重物品");continue;}
                if(R.Get(actor,"drivingVehicle")!=null || R.Flag(actor,"isDriving"))break;
                tried++;
                cooldown[row.ptr]=now+2;
                R.Call(basic,"OnPickUp",new object[]{null});
                remaining-=weight; // Native pickup may defer success, so reserve the whole weight.
            }
        }
        nearby.Clear();
        if((success>0 || !rv && tried>0) && Game.Exists(g.Controller,"RefreshInventoryPanels",0))
            R.Try(()=>R.Call(g.GC,"RefreshInventoryPanels"));
    }
}
