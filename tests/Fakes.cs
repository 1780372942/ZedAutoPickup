// Offline reflection targets only. These mimic the public contract, not Unity
// physics, pathfinding, IL2CPP patch dispatch or the workshop DLL's lifecycle.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnityEngine
{
    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
    }

    public struct Vector3
    {
        public float x,y,z;
        public Vector3(float a,float b,float c=0){x=a;y=b;z=c;}
    }
    public class Transform
    {
        public Vector3 position;
    }

    public enum KeyCode { None, F4, F5, F6, W, A, S, D, Space, LeftShift, RightShift, LeftControl, RightControl, LeftAlt, RightAlt }

    public static class Input
    {
        public static readonly HashSet<KeyCode> Held = new();
        public static readonly HashSet<KeyCode> Down = new();
        public static bool GetKeyDown(KeyCode key) => Down.Contains(key);
        public static bool GetKey(KeyCode key) => Held.Contains(key) || Down.Contains(key);
        public static void Reset() { Held.Clear(); Down.Clear(); }
    }

    public static class Time
    {
        public static int frameCount;
        public static float time;
        public static float timeScale = 1f;
    }

    public class GameObject
    {
        readonly Dictionary<Type, object> components = new();
        public bool activeInHierarchy = true, activeSelf = true;
        public T GetComponent<T>() where T : class =>
            components.TryGetValue(typeof(T), out var component) ? (T)component : null;
        public T AddComponent<T>() where T : class, new()
        {
            var component = new T();
            components[typeof(T)] = component;
            return component;
        }
    }

}

namespace ZedZone.Net
{
    public class NetworkManager
    {
        public static bool isOnline, isHost;
        public static NetworkManager instance=new();
        public int localPlayerId=2;
    }
    public class NetVehicleSync
    {
        public class State { public List<int> passengers=new(); }
        public static NetVehicleSync instance=new();
        public Dictionary<VehicleData,int> m_idByData=new();
        public State seats=new();
        public State GetSeats(int id)=>id==10?seats:null;
    }
    public static class NetItemSync
    {
        public static int releases;
        public static bool throwSync;
        public static void HostReleaseGroundItem(ItemData it)
        {
            if(throwSync)throw new InvalidOperationException("sync failure");
            ++releases;
        }
    }
}

public static class SystemNotificationPanel
{
    public static string Last="";
    public static void ShowNotificationSafe(string message,bool chime)=>Last=message;
}
public class GameController
{
    public static GameController instance=new();
    public HumanCharacterController playerCharacter=new();
    public bool initFinishFlag=true,isSoftPaused,failBefore,failAfter,noOp;
    public int updates;
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public void Update(){updates++;}
    public int refresh,removeCalls;
    public void RefreshInventoryPanels(){refresh++;}
    public void RemoveItemFromGround(BasicItem b)
    {
        removeCalls++;
        if(failBefore)throw new InvalidOperationException("remove before");
        if(noOp)return;
        b.gameObject.activeSelf=b.gameObject.activeInHierarchy=false;
        BasicItem.activeObjects.Remove(b);
        MapController.instance?.RemoveGroundItem(b);
        if(failAfter)throw new InvalidOperationException("remove after");
    }
}
public class CharacterData {public float maxCarryWeight=12; public sbyte zLevel=0;public InventoryData inventoryData=new();}
public class HumanCharacterController
{
    public BasicVehicle drivingVehicle;
    public bool isDriving,isSleeping,isPassenger,deadFlag,netDownedFlag;
    public CharacterData characterData=new();
    public Transform transform=new();
    public int standVz;
    public float totalLoadWeight;
}
public class VehicleData {public sbyte zLevel; public InventoryData inventoryData=new();}
public class BasicVehicle
{
    public class PhysicsBody { public Transform transform=new(); }
    public PhysicsBody m_rigidbody;
    public static List<BasicVehicle> s_liveVehicles=new();
    public VehicleData vehicleData=new();
    public Transform transform=new();
    public GameObject gameObject=new();
    public object driverCharacterController;
    public float vehicleBodyWorkHP=90;
    public int ZLevel;
}
public class ItemAttr
{
    public int itemId;
    public object itemType="Material";
    public string modGuid="",itemName="";
    public bool isMissingMod;
    public List<string> itemFeatures=new();
    public Dictionary<string,bool> itemFeatureDataDic=new();
    public int stackNumber=10;
}
public class ItemData
{
    public int itemId;
    public float itemNumberFloat=1,weight=1;
    public bool deployedFlag,unsavable,shell;
    public sbyte zLevel;
    public InventoryData inventoryData;
    public float GetItemTotalWeight()=>itemNumberFloat*weight;
    public ItemData CopyItemData(HashSet<InventoryData> seen)
    {
        if(seen==null)throw new InvalidOperationException("missing set");
        var c=(ItemData)MemberwiseClone();
        if(inventoryData!=null)c.inventoryData=new();
        return c;
    }
}
public class InventoryData
{
    public List<ItemData> itemList=new();
    public bool isLocked,disableStack,partial,refuse,throwAfterAdd,featureAllowed=true,blockMerge,partialMerge;
    public bool isPlayerInventory,inspected,ignoreRemove;
    public int maxSlots=12,changes;
    public Action afterInsert;
    public static bool IsUnsavableLiquidItem(ItemData d)=>d.unsavable;
    public bool PassesFeatureLimit(ItemAttr a)=>featureAllowed;
    public static bool CanMergeStack(ItemData a,ItemData b)=>a.itemId==b.itemId;
    public bool IsStackAllowed(ItemAttr a)=>!blockMerge;
    public bool TryAddItem(ItemData data,out bool partially,bool notify,bool stack)
    {
        partially=false;
        if(stack)
        {
            foreach(var it in itemList)
                if(it.itemId==data.itemId && it.itemNumberFloat<10)
                {
                    var diff=Math.Min(10-it.itemNumberFloat,data.itemNumberFloat);
                    if(partialMerge)diff/=2;
                    it.itemNumberFloat+=diff;
                    data.itemNumberFloat-=diff;
                    if(partialMerge){partially=true;return false;}
                    if(data.itemNumberFloat==0)return true;
                }
        }
        if(itemList.Count>=maxSlots||refuse)return false;
        itemList.Add(data);
        afterInsert?.Invoke();
        if(throwAfterAdd)throw new Exception("add failure");
        partially=partial;
        if(partial)data.itemNumberFloat=0.5f;
        return true;
    }
    public void RemoveItem(ItemData it,bool notify){if(!ignoreRemove)itemList.Remove(it);}
    public void SetOccupyDataDirty(){}
    public void RefreshTotalItemWeight(){changes++;}
    public void NotifyDataChanged(bool b,ItemData it,bool next){changes++;}
}
public class ItemManager
{
    public static ItemManager instance=new();
    public Dictionary<int,ItemAttr> items=new();
    public ItemAttr GetItemAttrById(int id)=>items.GetValueOrDefault(id);
}
public class DropEffect {public bool onGround=true;}
public class BasicItem
{
    static long seq;
    public static List<BasicItem> activeObjects=new();
    public IntPtr Pointer=new IntPtr(++seq);
    public Transform transform=new();
    public GameObject gameObject=new();
    public object stuckHost,stuckFollower;
    public bool isStandHidden;
    public int standVz;
    public float initTime;
    public ItemData itemData;
    public ItemAttr itemAttr;
    public int pickupCalls;
    public void OnPickUp(object who)
    {
        pickupCalls++;
        var gc=GameController.instance;
        var p=gc.playerCharacter;
        var bag=p.characterData.inventoryData;
        if(bag.itemList.Count>=bag.maxSlots)return;
        bag.itemList.Add(itemData);
        p.totalLoadWeight+=itemData.GetItemTotalWeight();
        gc.RemoveItemFromGround(this);
    }
}
public static class PetSystem
{
    public static Dictionary<ItemData,bool> groundItemClaims=new();
    public static List<Pet> activePets=new();
    public class Pet{public BasicItem pendingToyItem;}
}
public static class VoxelSurfaceAnchor { public static bool IsSameLevel(int a,int b)=>a==b; }
public static class NearbyItemInventoryPanel
{
    public static bool blocked;
    public static bool IsInjectedTurretShellItem(ItemData d)=>d.shell;
    public static object GetEnterableContainerList()=>new object();
    public static bool IsSeparatedByContainerWall(object walls,Vector2 from,Vector2 to)=>blocked;
}
