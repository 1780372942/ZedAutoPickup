using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace ZedAutoPickup;

// One synchronous transaction on the game's update thread. No queued instruction
// can outlive a change of owner or seat. Never delete a donor on partial success.
internal sealed class Transfer
{
    readonly Game g;
    readonly object box,stock,source,attr,drop,donor;
    readonly ExteriorGround exterior;
    readonly int id;
    readonly float amount;
    readonly List<(object item,float before)> ledger=new();
    object copy;
    MethodInfo undo;
    static MethodInfo Resolve(Type owner,string name,bool module,params Type[] args)
    {
        return R.Methods(owner,name,args.Length).SingleOrDefault(f=>f.IsStatic==module &&
            f.GetParameters().Select((p,i)=>p.ParameterType.IsAssignableFrom(args[i])).All(x=>x))
            ?? throw new MissingMethodException(owner.FullName,name);
    }
    internal Transfer(Game game,object inventory,object basic,object item,object definition,object origin=null,ExteriorGround exterior=null)
    {
        this.exterior=exterior;
        g=game; box=inventory; stock=R.Get(inventory,"itemList");
        source=item; attr=definition; drop=basic; donor=origin;
        id=Convert.ToInt32(R.Get(source,"itemId")); amount=Qty(source);
    }
    static float Qty(object x) => R.Num(x,"itemNumberFloat");
    static bool Equal(double a,double b) => Math.Abs(a-b)<0.0001;
    internal static bool Contains(object list,object item)
    {
        if(list is not System.Collections.IList)
        {
            var contains=R.Methods(list.GetType(),"Contains",1).FirstOrDefault(m=>
                m.ReturnType==typeof(bool) && m.GetParameters()[0].ParameterType.IsInstanceOfType(item));
            if(contains!=null)return contains.Invoke(list,new[]{item}) is true;
        }
        for(int i=Game.Count(list)-1;i>=0;i--)
            if(R.Same(Game.At(list,i),item))return true;
        return false;
    }
    bool AtSource()
    {
        if(donor!=null)return Contains(R.Get(donor,"itemList"),source);
        if(exterior!=null)return exterior.Matches(g,drop,source,box);
        var ground=g.Ground??throw new InvalidOperationException("地面清单失效");
        return Contains(ground,drop) && Game.Active(drop) && R.Same(R.Opt(drop,"itemData"),source);
    }
    void Refresh()
    {
        if(Game.Exists(box.GetType(),"SetOccupyDataDirty",0))R.Call(box,"SetOccupyDataDirty");
        if(Game.Exists(box.GetType(),"RefreshTotalItemWeight",0))R.Call(box,"RefreshTotalItemWeight");
    }
    void Revert()
    {
        var restore=new List<object>();
        foreach(var row in ledger)
        {
            if(!Contains(stock,row.item))throw new InvalidOperationException("储物堆叠已被外部改动");
            if(Equal(Qty(row.item),row.before))continue;
            R.Set(row.item,"itemNumberFloat",row.before);
            restore.Add(row.item);
        }
        if(Contains(stock,copy))undo.Invoke(box,new[]{copy,true});
        foreach(var entry in restore)R.Try(()=>R.Call(box,"NotifyDataChanged",true,entry,false));
        Refresh();
        if(Contains(stock,copy))throw new InvalidOperationException("入库回滚失败");
    }
    bool PutWhole()
    {
        if(stock==null || !g.CanCollect || R.Opt(box,"isLocked") is not false ||
            !float.IsFinite(amount) || amount<0.0001f)return false;
        if(Game.Exists(box.GetType(),"PassesFeatureLimit",1) && R.Call(box,"PassesFeatureLimit",attr) is not true)return false;
        // Do not duplicate containers carrying other items or a locked inventory.
        var nested=R.Opt(source,"inventoryData");
        if(nested!=null && (R.Opt(nested,"isLocked") is not false ||
            R.Opt(nested,"itemList") is not object contents || Game.Count(contents)>0))return false;
        var add=R.Methods(box.GetType(),"TryAddItem",4).Single(m=>
        {
            var p=m.GetParameters();
            return p[0].ParameterType.IsInstanceOfType(source) && p[1].ParameterType==typeof(bool).MakeByRefType()
                && p[2].ParameterType==typeof(bool) && p[3].ParameterType==typeof(bool) && m.ReturnType==typeof(bool);
        });
        var clone=R.Fn(source.GetType(),"CopyItemData",1);
        undo=Resolve(box.GetType(),"RemoveItem",false,source.GetType(),typeof(bool));
        var visited=clone.GetParameters()[0].ParameterType;
        object graph=visited.IsGenericType && visited.Name.StartsWith("HashSet")?Activator.CreateInstance(visited):null;
        copy=clone.Invoke(source,new[]{graph});
        if(copy==null || R.Same(copy,source) || !Equal(Qty(copy),amount) ||
            Convert.ToInt32(R.Get(copy,"itemId"))!=id || Contains(stock,copy) ||
            (nested!=null && (R.Opt(copy,"inventoryData") is not object cloneInv || R.Same(nested,cloneInv))))return false;
        bool stack=R.Opt(box,"disableStack") is false && R.Opt(attr,"stackNumber") is object max
            && Convert.ToSingle(max)>1 && Game.Exists(g.Inventory,"CanMergeStack",2)
            && Game.Exists(box.GetType(),"IsStackAllowed",1) && R.Call(box,"IsStackAllowed",attr) is true;
        double spare=0;
        int n=Game.Count(stock);
        for(int i=0;i<n;i++)
        {
            var item=Game.At(stock,i);
            if(item==null || Convert.ToInt32(R.Get(item,"itemId"))!=id)continue;
            if(R.Same(item,source))return false;
            float old=Qty(item);
            ledger.Add((item,old));
            if(stack && R.Call(g.Inventory,"CanMergeStack",item,source) is true)
                spare+=Math.Max(0,R.Num(attr,"stackNumber")-old);
        }
        bool merge=stack && spare>=amount;
        if(merge)Resolve(box.GetType(),"NotifyDataChanged",false,typeof(bool),source.GetType(),typeof(bool));
        object[] args={copy,false,true,merge};
        try
        {
            bool ok=add.Invoke(box,args) is true && args[1] is false;
            bool placed=Contains(stock,copy);
            double gain=placed?Qty(copy):0;
            foreach(var row in ledger)
            {
                if(!Contains(stock,row.item))throw new InvalidOperationException("车尾原有物品发生变化");
                double diff=Qty(row.item)-row.before;
                if(diff<0 || (!merge && diff!=0))ok=false;
                gain+=diff;
            }
            if(ok && (placed||merge) && Equal(gain,amount) && Equal(Qty(source),amount) && AtSource() && g.CanCollect)
                return true;
        }
        catch{Revert();throw;}
        Revert();
        return false;
    }
    static IEnumerable<object> Destinations(object actor,object trunk)
    {
        if(trunk!=null){yield return trunk;yield break;}
        var cd=R.Get(actor,"characterData");
        var kit=R.Opt(cd,"characterEquipmentData");
        yield return R.Opt(R.Opt(kit,"backpackItemData"),"inventoryData");
        yield return R.Opt(cd,"inventoryData");
        foreach(var name in new[]{"torseItemList","legItemList"})
        {
            var items=R.Opt(kit,name);
            if(items==null)continue;
            for(int i=0;i<Game.Count(items);i++)yield return R.Opt(Game.At(items,i),"inventoryData");
        }
    }
    internal static bool FromCorpse(Game g,object actor,object trunk,object originInventory,object item,object attr)
    {
        if(!g.CanCollect || R.Opt(originInventory,"isLocked") is not false)return false;
        if(trunk!=null && !R.Same(trunk,R.Opt(R.Opt(actor,"vehicleData"),"inventoryData")))return false;
        if(trunk==null && (!R.Same(actor,g.Player)||R.Get(actor,"drivingVehicle")!=null||R.Flag(actor,"isDriving")))return false;
        var remove=Resolve(originInventory.GetType(),"RemoveItem",false,item.GetType(),typeof(bool));
        var attempted=new List<object>();
        foreach(var dst in Destinations(actor,trunk))
        {
            if(dst==null || R.Same(dst,originInventory) || attempted.Any(x=>R.Same(x,dst)))continue;
            attempted.Add(dst);
            var tx=new Transfer(g,dst,null,item,attr,originInventory);
            if(!tx.AtSource())return false;
            if(!tx.PutWhole())continue;
            try{remove.Invoke(originInventory,new[]{item,true});}
            catch
            {
                if(tx.AtSource())tx.Revert();
                throw;
            }
            if(tx.AtSource()){tx.Revert();return false;}
            tx.Refresh();
            R.Try(()=>R.Call(originInventory,"RefreshTotalItemWeight"));
            return true;
        }
        return false;
    }
    internal bool Commit()
    {
        var gc=g.GC;
        bool online=g.Online;
        if(gc==null || !AtSource())return false;
        var remove=Resolve(gc.GetType(),"RemoveItemFromGround",false,drop.GetType());
        var release=online?Resolve(g.Sync??throw new TypeLoadException("NetItemSync"),"HostReleaseGroundItem",true,source.GetType()):null;
        if(!PutWhole())return false;
        if(exterior!=null)
        {
            // A storage callback may replace the vehicle or unload the area.
            // Recheck before deletion. Only the game's own ground removal may
            // unregister an entity and delete its persistent ground record.
            bool valid;
            try{valid=AtSource() && Equal(Qty(source),amount);}
            catch{Revert();throw;}
            if(!valid){Revert();return false;}
            try{remove.Invoke(gc,new[]{drop});}
            catch
            {
                if(exterior.HasRecord(source) || exterior.HasEntity(drop))Revert();
                throw;
            }
            if(exterior.HasRecord(source) || exterior.HasEntity(drop))
            {
                Revert();
                throw new InvalidOperationException("车外物品仍有地面记录，已撤销入库并停止拾取");
            }
            if(!exterior.Current())throw new InvalidOperationException("车外区域已切换，停止拾取");
            Refresh();
            return true;
        }
        try
        {
            release?.Invoke(null,new[]{source});
            remove.Invoke(gc,new[]{drop});
        }
        catch
        {
            // If removal already completed, undoing would destroy the only copy.
            if(AtSource())Revert();
            throw;
        }
        if(AtSource())
        {
            Revert();
            throw new InvalidOperationException("地面物品未移除，停止自动拾取");
        }
        Refresh();
        return true;
    }
}
