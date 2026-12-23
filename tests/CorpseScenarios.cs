using System;
using System.IO;
using System.Linq;
using UnityEngine;
using ZedZone.Net;

internal static partial class Scenarios
{
    static void ResetCorpses()
    {
        TerrainObject_Corpse.ActiveCorpses.Clear();
        CharacterLootObject.ActiveLootObjects.Clear();
        MonsterManager.instance=new();
        BasicCharacterController.obstruction=null;
        NetContainerSync.instance=new();
        NetSharedInventory.instance=new();
        NetCorpseSync.viewed=null;
    }
    static ItemData Loot(int id=0,float amount=1,string type="Material")
    {
        ItemManager.instance.items[id]=new(){itemId=id,itemType=type};
        return new(){itemId=id,itemNumberFloat=amount};
    }
    static TerrainObject_Corpse Body(float x=1)
    {
        var body=new TerrainObject_Corpse{loot=new(){itemList=new(){Loot()}}};
        body.transform.position=new(x,0);
        TerrainObject_Corpse.ActiveCorpses.Add(body);
        return body;
    }
    static CharacterLootObject CharacterBody(float x=1)
    {
        var body=new CharacterLootObject();
        body.transform.position=new(x,0);
        body.inventoryData.itemList.Add(Loot());
        CharacterLootObject.ActiveLootObjects.Add(body);
        return body;
    }
    static void CorpseScenarios()
    {
        Restart();var body=Body();
        Step();Check(body.generateCalls==0 && bag.itemList.Count==0,"自动拾取关闭时不生成战利品");
        F4();
        Check(body.generateCalls==1 && body.lastChance==body.generateLootFloat && body.interactions==0 &&
            !body.IsConsumed && body.objectData.inventoryData==body.loot && body.loot.inspected &&
            body.loot.itemList.Count==0 && bag.itemList.Single().itemId==0 && gc.refresh==1,
            "怪物首次按原概率生成并转入背包，不打开交互窗口或消耗尸体");
        Step(1);Step(1);
        Check(body.generateCalls==1 && bag.itemList.Single().itemNumberFloat==1,"已取空的尸体不再生成");
        Restart();var empty=Body();empty.objectData.inventoryData=new();
        var inspected=Body();inspected.isCorpseInspected=true;
        var noRoll=Body();noRoll.loot=null;
        F4();Step(1);
        Check(empty.generateCalls==0 && inspected.generateCalls==0 && noRoll.generateCalls==1 &&
            bag.itemList.Count==0,"预先空库存、检查过的尸体和首次无掉落均不重掷");
        Restart(defaults.Replace("FootDeny=","FootDeny=0").Replace("FootAllow=","FootAllow=0,29"));
        body=Body();body.loot.itemList.AddRange(new[]{Loot(29),Loot(220,1,"Food"),Loot(2)});
        F4();
        Check(bag.itemList.Select(i=>i.itemId).OrderBy(i=>i).SequenceEqual(new[]{2,29}) &&
            body.loot.itemList.Select(i=>i.itemId).SequenceEqual(new[]{0,220}),
            "搜尸使用分类和额外 ID，排除优先，未选战利品留在尸体内");
        Restart(defaults.Replace("Foot=材料","Foot=医疗"));body=Body();
        body.loot.itemList.Add(Loot(220,1,"Food"));F4();
        Check(bag.itemList.Single().itemId==220 && body.loot.itemList.Single().itemId==0,
            "步行搜尸按人物名单");
        if(WithRV)
        {
            Board();Step(1);
            Check(box.itemList.Single().itemId==0 && body.loot.itemList.Count==0 && bag.itemList.Count==1 &&
                body.generateCalls==1,"上车切换房车名单，剩余合格物品进入车尾");
            Leave();VehicleState(inside:true);p.transform.position=new(100,0);
            var nearPlayer=Body(101);var nearCar=Body(6);var tooFar=Body(6.01f);Step(1);
            Check(box.itemList.Single().itemNumberFloat==2 && nearCar.generateCalls==1 &&
                nearPlayer.generateCalls==0 && tooFar.generateCalls==0,"车厢内以车体为圆心搜尸，包含半径边界");
            VehicleState();nearPlayer.loot.itemList.Add(Loot(220,1,"Food"));
            Step(1);Check(nearPlayer.generateCalls==0,"下车缓冲期不搜尸");
            Step(1);Check(nearPlayer.generateCalls==1 && bag.itemList.Single().itemNumberFloat==2 &&
                nearPlayer.loot.itemList.Single().itemId==0,"下车恢复人物名单与位置");
        }
        Restart();var edge=Body(2.5f);var far=Body(2.51f);var upper=Body();upper.objectData.zLayer=1;
        var roof=Body();roof.standVz=1;var hidden=Body();BasicCharacterController.obstruction=hidden.transform;
        F4();
        Check(edge.generateCalls==1 && far.generateCalls==0 && upper.generateCalls==0 && roof.generateCalls==0 &&
            hidden.generateCalls==0,"步行搜尸半径边界、楼层、地表与障碍物");
        Restart();NearbyItemInventoryPanel.blocked=true;body=Body();F4();
        Check(body.generateCalls==0,"隔着集装箱壁不搜尸");
        NearbyItemInventoryPanel.blocked=false;Step(1);
        Check(body.generateCalls==1 && bag.itemList.Count==1,"障碍移除后恢复搜尸");
        CorpseProtection();
        CorpseTransactions();
        CorpseNetworking();
        CorpsePreferences();
    }
    static void CorpseProtection()
    {
        void Protected(string label,Action<TerrainObject_Corpse> setup)
        {
            Restart();var skip=Body();setup(skip);var valid=Body(2);F4();
            Check(skip.generateCalls==0 && skip.loot.itemList.Count==1 && valid.generateCalls==1 &&
                bag.itemList.Single().itemNumberFloat==1,label);
        }
        Protected("保护玩家尸体",b=>b.objectData.playerCorpse=true);
        Protected("保护有主尸体",b=>b.objectData.ownerId=7);
        Protected("保护玩家放置的尸体",b=>b.objectData.isPlayerBuilt=true);
        Protected("保护动物",b=>{b.objectData.monster="39";MonsterManager.instance.monsters[39]=new(){monsterId=39,isAnimal=true};});
        Protected("保护人类 NPC",b=>{b.objectData.monster="40";MonsterManager.instance.monsters[40]=new(){
            monsterId=40,monsterSpeciesType=MonsterSpecies.Human};});
        foreach(int id in new[]{0,200,201,202})
            Protected("保护特殊身份 #"+id,b=>{
                b.objectData.monster=id.ToString();MonsterManager.instance.monsters[id]=new(){monsterId=id};
            });
        Protected("未知怪物不生成",b=>b.objectData.monster="999");
        Protected("保护尸堆",b=>b.gameObject.AddComponent<TerrainObject_CorpsePile>());
        Protected("保护尸潮堆",b=>b.gameObject.AddComponent<TerrainObject_HordeCorpseHeap>());
        Protected("保护燃烧中的尸体",b=>b.IsBurning=true);
        Protected("保护被抬起的尸体",b=>b.IsLifted=true);
        Protected("不搜已消耗的尸体",b=>b.IsConsumed=true);
        Protected("保护锁定的尸体库存",b=>{b.objectData.inventoryData=b.loot;b.loot.isLocked=true;});
        Protected("保护玩家背包",b=>{b.objectData.inventoryData=b.loot;b.loot.isPlayerInventory=true;});
        Restart();var player=CharacterBody();player.corpseTerrainObjectDataTemp.playerCorpse=true;
        var animal=CharacterBody();animal.attr.isAnimal=true;
        var human=CharacterBody();human.attr.monsterSpeciesType=MonsterSpecies.Human;
        var zombie=CharacterBody();F4();
        Check(new[]{player,animal,human}.All(c=>c.inventoryData.itemList.Count==1) &&
            zombie.inventoryData.itemList.Count==0 && bag.itemList.Single().itemNumberFloat==1,
            "角色掉落仅取丧尸，跳过玩家、人类和动物");
    }
    static void CorpseTransactions()
    {
        Restart();bag.maxSlots=0;var body=Body();F4();Step(1);
        Check(bag.itemList.Count==0 && body.loot.itemList.Single().itemNumberFloat==1 &&
            body.generateCalls==1,"背包已满，完整战利品留在尸体内");
        bag.maxSlots=1;Step(1);Check(body.loot.itemList.Count==0 && bag.itemList.Count==1 &&
            body.generateCalls==1,"腾出容量后转入原战利品，不重新生成");
        Restart();body=Body();body.loot.itemList[0].itemNumberFloat=3;
        bag.itemList.Add(Loot(0,4));bag.partialMerge=true;F4();
        Check(body.loot.itemList.Single().itemNumberFloat==3 && bag.itemList.Single().itemNumberFloat==4,
            "搜尸部分堆叠失败回滚原数量");
        if(WithRV)
        {
            Restart();Board();box.maxSlots=0;body=Body();F4();
            Check(box.itemList.Count==0 && bag.itemList.Count==0 && body.loot.itemList.Count==1,
                "搜尸车尾满时不转入人物背包");
            Restart();Board();box.partial=true;body=Body();F4();
            Check(box.itemList.Count==0 && body.loot.itemList.Single().itemNumberFloat==1,
                "搜尸车尾落位不完整撤销副本");
        }
        Restart();body=Body();body.loot.ignoreRemove=true;F4();
        Check(bag.itemList.Count==0 && body.loot.itemList.Count==1,"尸体库存移除失败撤销入包");
        Restart();body=Body();body.loot.itemList[0].itemNumberFloat=7;body.loot.itemList.Add(Loot(2,7));F4();
        Check(bag.itemList.Single().itemNumberFloat==7 && body.loot.itemList.Single().itemNumberFloat==7,
            "同轮搜尸累加负重，超重物品不移动");
    }
    static void CorpseNetworking()
    {
        Restart(client:true);var body=Body();F4();
        Check(body.generateCalls==0 && NetSharedInventory.instance.notifications.Count==0,
            "联机客机不生成或搜取战利品");
        Restart(host:true);body=Body();var sync=NetContainerSync.instance;var shared=NetSharedInventory.instance;
        sync.busyBody=body;F4();Check(body.generateCalls==0,"队友查看地形尸体时不生成");
        sync.busyBody=null;sync.locked=body.key;Step(1);Check(body.generateCalls==0,"队友锁定尸体时不生成");
        sync.locked=null;shared.pending=body.key;Step(1);Check(body.generateCalls==0,"网络转移期间跳过尸体");
        shared.pending=null;body.key="";Step(1);Check(body.generateCalls==0,"无共享容器键不写入");
        body.key="terrain/1";Step(1);Step(1);
        Check(body.generateCalls==1 && bag.itemList.Count==1 && shared.notifications.SequenceEqual(new[]{body.key}) &&
            NetItemSync.releases==0,"房主解锁后搜尸，只通知一次共享容器变更");
        Restart(host:true);body=Body();body.objectData.inventoryData=body.loot;
        shared=NetSharedInventory.instance;shared.viewed=body.loot;
        var character=CharacterBody(2);NetCorpseSync.viewed=character;F4();
        Check(body.loot.itemList.Count==1 && character.inventoryData.itemList.Count==1 &&
            shared.notifications.Count==0 && bag.itemList.Count==0,"共享库存和角色尸体有队友查看时均不操作");
        shared.viewed=null;NetCorpseSync.viewed=null;Step(1);
        Check(bag.itemList.Single().itemNumberFloat==2 && shared.notifications.SequenceEqual(new[]{body.key,character.key}),
            "关闭查看后按各自容器键同步两种尸体");
        if(!WithRV)return;
        Restart(host:true);Board();body=Body();var drop=Drop();sync=NetContainerSync.instance;
        shared=NetSharedInventory.instance;sync.busyCar=car;F4();
        Check(ground.Count==1 && box.itemList.Count==0 && body.generateCalls==0,"车辆储物忙时暂停地面与尸体拾取");
        sync.busyCar=null;shared.viewed=box;Step(1);
        Check(ground.Count==1 && box.itemList.Count==0 && body.generateCalls==0,"队友查看车尾时暂停两条拾取路径");
        shared.viewed=null;sync.viewedGround=drop.itemData;Step(1);
        Check(ground.Count==1 && NetItemSync.releases==0 && box.itemList.Single().itemNumberFloat==1 &&
            body.generateCalls==1,"跳过队友查看的地面物品，不妨碍已解锁的搜尸入库");
        sync.viewedGround=null;Step(1);
        Check(ground.Count==0 && NetItemSync.releases==1 && box.itemList.Single().itemNumberFloat==2,
            "队友关闭地面物品后恢复同步");
    }
    static void CorpsePreferences()
    {
        string legacy=string.Join("\n",defaults.Split('\n').Where(l=>!l.StartsWith("FootCorpses=") && !l.StartsWith("RVCorpses=")));
        string footOnly=legacy+"\nFootCorpses=true\nRVCorpses=false\n";
        string rvOnly=legacy+"\nFootCorpses=false\nRVCorpses=true\n";
        Restart(rvOnly);var body=Body();Drop();F4();
        Check(body.generateCalls==0 && bag.itemList.Count==1,"步行关闭搜尸，地面拾取正常");
        if(WithRV)
        {
            Board();Step(1);Check(body.generateCalls==1 && box.itemList.Count==1,"房车搜尸独立开启");
            Restart(footOnly);Board();body=Body();Drop();F4();
            Check(body.generateCalls==0 && box.itemList.Count==1,"房车关闭搜尸，地面拾取正常");
            File.WriteAllText(settings,rvOnly);F4(KeyCode.LeftControl);Step(1);
            Check(body.generateCalls==1 && box.itemList.Single().itemNumberFloat==2,"热重载后按新的房车开关搜尸");
        }
        else
        {
            File.WriteAllText(settings,footOnly);F4(KeyCode.RightControl);Step(1);
            Check(body.generateCalls==1 && bag.itemList.Sum(i=>i.itemNumberFloat)==2,"独立模式热重载步行搜尸");
        }
        Restart(legacy);body=Body();F4();var next=Body();Board();Step(1);
        Check(body.generateCalls==1 && next.generateCalls==(WithRV?1:0) && bag.itemList.Count==1 && box.itemList.Count==(WithRV?1:0),
            "旧版名单默认开启搜尸，仅适用于可用模式");
        Restart(legacy+"\nRVCorpses=invalid\n");body=Body();Drop();F4();
        Check(body.generateCalls==0 && ground.Count==1 && SystemNotificationPanel.Last.Contains("读取失败"),
            "搜尸开关格式错误时停止自动拾取");
    }
}
