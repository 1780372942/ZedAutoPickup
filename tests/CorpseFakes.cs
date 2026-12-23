using System.Collections.Generic;
using UnityEngine;

public enum MonsterSpecies { Zombie, Human, Animal }
public class MonsterAttr
{
    public int monsterId=37;
    public bool isAnimal;
    public MonsterSpecies monsterSpeciesType=MonsterSpecies.Zombie;
}
public class MonsterManager
{
    public static MonsterManager instance=new();
    public Dictionary<int,MonsterAttr> monsters=new() { [37]=new() };
    public MonsterAttr GetMonsterAttrById(int id)=>monsters.GetValueOrDefault(id);
}
public class TerrainObjectData
{
    public string monster="37";
    public string GetProperty(int index)=>index==0?monster:null;
    public InventoryData inventoryData;
    public int zLayer;
    public bool isPlayerBuilt,playerCorpse;
    public ulong ownerId;
}
public class ChunkData
{
    public List<BasicItem> groundItemList=new();
    public List<ItemData> groundItemdataList=new();
    public static bool IsPlayerCorpse(TerrainObjectData data)=>data.playerCorpse;
}
public static class BasicCharacterController
{
    public static Transform obstruction;
    public static bool IsMeleeOccluded(Vector2 from,Vector2 to,Transform t)=>t==obstruction;
}
public class TerrainObject_HordeCorpseHeap { }
public class TerrainObject_CorpsePile { }
public class TerrainObject_Corpse
{
    public static List<TerrainObject_Corpse> ActiveCorpses=new();
    public Transform transform=new();
    public GameObject gameObject=new();
    public TerrainObjectData objectData=new();
    public int standVz;
    public bool IsConsumed,IsConsumedOrFading,IsLifted,IsBurning,isCorpseInspected;
    public float generateLootFloat=0.65f,lastChance;
    public int generateCalls,interactions;
    public InventoryData loot;
    public string key="terrain/37";
    public void GenerateLootItems(float chance)
    {
        generateCalls++;
        lastChance=chance;
        objectData.inventoryData=loot;
    }
    public void Interact(){interactions++;}
}
public class CharacterLootObject
{
    public static List<CharacterLootObject> ActiveLootObjects=new();
    public Transform transform=new();
    public GameObject gameObject=new();
    public TerrainObjectData corpseTerrainObjectDataTemp=new();
    public int standVz,zLevel;
    public bool IsConsumed,IsConsumedOrFading,IsLifted,IsBurning,isPlayer;
    public InventoryData inventoryData=new();
    public MonsterAttr attr=new();
    public string key="character/37";
}

namespace ZedZone.Net
{
    public class NetContainerSync
    {
        public static NetContainerSync instance=new();
        public BasicVehicle busyCar;
        public ItemData viewedGround;
        public TerrainObject_Corpse busyBody;
        public string locked;
        public static bool HostIsVehicleStorageBusy(BasicVehicle car,int index)=>instance.busyCar==car;
        public static bool HostIsGroundItemViewedByOthers(ItemData item)=>instance.viewedGround==item;
        public static bool HostIsContainerBusy(TerrainObject_Corpse body)=>instance.busyBody==body;
        public static string GetContainerKey(TerrainObject_Corpse body)=>body.key;
        public bool HostIsCorpseLockedByOther(string key,Vector2 position,int layer,int monster,int player)=>locked==key;
    }
    public class NetSharedInventory
    {
        public static NetSharedInventory instance=new();
        public InventoryData viewed;
        public string pending;
        public List<string> notifications=new();
        public static bool HostHasRemoteViewersOfInventory(InventoryData inv)=>instance.viewed==inv;
        public static bool HostHasPendingTransfers(string key)=>instance.pending==key;
        public static void HostNotifyChanged(string key)=>instance.notifications.Add(key);
    }
    public static class NetCorpseSync
    {
        public static CharacterLootObject viewed;
        public static bool HostIsCorpseViewedByOthers(CharacterLootObject body,int player)=>viewed==body;
        public static string TryGetCorpseLockKey(CharacterLootObject body)=>body.key;
        public static Vector2 ResolveCorpsePosition(CharacterLootObject body)=>
            new(body.transform.position.x,body.transform.position.y);
    }
}
