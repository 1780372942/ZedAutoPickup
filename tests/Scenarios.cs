using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using ZedZone.Net;
using ZedAutoPickup;

internal static partial class Scenarios
{
    static int passed;
    static string settings,defaults;
    static Type shipping;
    static MethodInfo attach,detach;
    static GameController gc=>GameController.instance;
    static HumanCharacterController p=>gc.playerCharacter;
    static InventoryData bag=>p.characterData.inventoryData;
    static BasicVehicle car;
    static InventoryData box=>car.vehicleData.inventoryData;
    static List<BasicItem> ground=>BasicItem.activeObjects;
    static void Check(bool ok,string test)
    {
        if(!ok)throw new Exception("FAIL "+test+" | "+SystemNotificationPanel.Last);
        Console.WriteLine("ok "+(++passed)+"  "+test);
    }
    static void Restart(string config=null,bool host=false,bool client=false)
    {
        detach.Invoke(null,null);
        GameController.instance=new();
        MapController.instance=new();
        car=new();
        BasicVehicle.s_liveVehicles=new(){car};
        NetworkManager.isOnline=host||client;
        NetworkManager.isHost=host;
        NetVehicleSync.instance=new();
        NetItemSync.releases=0;
        NetItemSync.throwSync=false;
        VehicleState();
        ItemManager.instance=new();
        ResetCorpses();
        PetSystem.activePets.Clear();PetSystem.groundItemClaims.Clear();
        NearbyItemInventoryPanel.blocked=false;
        SystemNotificationPanel.Last="";
        Time.time=10;Time.timeScale=1;Input.Reset();ground.Clear();
        File.WriteAllText(settings,config??defaults);
        attach.Invoke(null,new object[]{settings});
    }
    static void Step(float increment=0.3f,params KeyCode[] keys)
    {
        Time.frameCount++;Time.time+=increment;
        foreach(var k in keys)Input.Down.Add(k);
        gc.Update();
        Input.Reset();
    }
    static void F4(params KeyCode[] modifiers)=>Step(0.3f,modifiers.Append(KeyCode.F4).ToArray());
    static BasicItem Drop(int id=0,string type="Material",float x=1,float n=1)
    {
        var b=new BasicItem{itemData=new(){itemId=id,itemNumberFloat=n},itemAttr=new(){itemId=id,itemType=type}};
        b.transform.position=new(x,0);
        ground.Add(b);
        return b;
    }
    static void Board(){p.drivingVehicle=car;p.isDriving=true;car.driverCharacterController=p;}
    static void Leave(){p.drivingVehicle=null;p.isDriving=false;car.driverCharacterController=null;}
    static void Classifications()
    {
        var c=shipping.Assembly.GetType("ZedAutoPickup.Categories");
        const BindingFlags hidden=BindingFlags.Static|BindingFlags.NonPublic;
        string[] names=(string[])c.GetField("Names",hidden).GetValue(null);
        string Group(ItemAttr a)=>(string)c.GetMethod("Classify",hidden).Invoke(null,new object[]{a,a.itemId});
        var matrix=new (int,string,string)[]{
            (0,"Material","材料"),(29,"Material","零件"),(310,"MeleeWeapon","工具"),(63,"Material","车配件"),
            (80,"Material","能源"),(242,"Food","种子"),(200,"Food","食品"),(220,"Food","医疗"),
            (400,"RangedWeapon","武器"),(515,"Ammo","弹药"),(710,"Clothing","装备"),(901,"Deployable","防御"),
            (910,"Deployable","家居"),(1905,"Food","宠物"),(1000,"Container","容器"),(40,"Material","其他")
        };
        Check(names.SequenceEqual(matrix.Select(x=>x.Item3)),"16 个分类名称和顺序");
        foreach(var row in matrix)Check(Group(new(){itemId=row.Item1,itemType=row.Item2})==row.Item3,
            row.Item3+" #"+row.Item1);
        Check(Group(new(){itemId=30,itemFeatures=new(){"Bandage"}})=="材料","布能包扎仍归材料");
        Check(Group(new(){itemId=23,itemFeatures=new(){"Bandage"}})=="材料","植物纤维属于材料");
        Check(Group(new(){itemId=1905,modGuid="Other",itemType="Food"})=="食品","模组 ID 不套用原版特例");
        Check(Group(new(){itemId=1905,modGuid="Other",itemType="Material",itemFeatureDataDic=new(){{"VehicleTire",true}}})=="车配件","兼容动态特性字典");
        Check(Group(new(){itemId=31415,itemType=6})=="弹药","数字枚举类型");
        Check(Group(new(){itemId=4,itemType="NewType"})==null,"未知类别拒收");
        Check(Group(new(){itemId=0,isMissingMod=true})==null,"缺失模组占位拒收");
    }
    static void OnFoot()
    {
        Restart();var wood=Drop();Drop(220,"Food");Drop(29);Drop(400,"RangedWeapon");
        Step();Check(ground.Count==4,"初始关闭");
        F4();Check(wood.pickupCalls==1 && bag.itemList.Single()==wood.itemData && ground.Count==3,"仅材料，走原版角色拾取");
        Check(box.itemList.Count==0,"站在车旁不入库");
        F4();Drop();Step();Check(ground.Count==4,"开关关闭后停捡");
        Restart(defaults.Replace("Foot=材料","Foot=材料、医疗").Replace("FootAllow=","FootAllow=0,29").Replace("FootDeny=","FootDeny=0"));
        Drop();Drop(29);Drop(220,"Food");Drop(400,"RangedWeapon");F4();
        Check(bag.itemList.Select(x=>x.itemId).SequenceEqual(new[]{29,220}),"排除优先，额外 ID 和分类同时生效");
        Restart(defaults.Replace("Foot=材料","Foot="));Drop();F4();Check(ground.Count==1,"空白名单不拾取");
        File.WriteAllText(settings,defaults);F4(KeyCode.LeftControl);Step();
        Check(ground.Count==0,"Ctrl+F4 重读");
        File.WriteAllText(settings,defaults.Replace("Foot=材料","Foot=全部"));Drop();F4(KeyCode.RightControl);Step();
        Check(ground.Count==1 && SystemNotificationPanel.Last.Contains("读取失败"),"错误配置关闭，不沿用旧规则");
        foreach(var bad in new[]{"FootAllow=-1","RVRadius=13","FootRadius=NaN","Key=无效键","FootRadius=0"})
        {
            var key=bad.Split('=')[0]+"=";
            var orig=defaults.Split('\n').First(l=>l.StartsWith(key)).TrimEnd('\r');
            Restart(defaults.Replace(orig,bad));Drop();F4();
            Check(ground.Count==1 && SystemNotificationPanel.Last.Contains("读取失败"),"拦截 "+bad);
        }
        Restart();Drop(0,x:2.51f);var edge=Drop(2,x:2.5f);F4();
        Check(ground.Count==1 && edge.pickupCalls==1,"步行半径边界");
        Restart();Drop(0,n:4);Drop(2,n:10);F4();Check(bag.itemList.Count==1 && ground.Count==1,"每轮累积负重");
        Restart();bag.maxSlots=0;var blocked=Drop();F4();Step();
        Check(ground.Count==1 && blocked.pickupCalls==1,"满包保留，短时间不重试");
        bag.maxSlots=1;Step(2.1f);Check(ground.Count==0,"腾出位置后重新尝试");
        Restart();var viaManager=Drop();ItemManager.instance.items[0]=viaManager.itemAttr;viaManager.itemAttr=null;F4();
        Check(ground.Count==0,"掉落缺属性时查注册表");
        Restart();for(int i=0;i<6;i++)Drop();F4();Check(ground.Count==2,"单轮最多四组");
        Step();Check(ground.Count==0,"后续轮继续收取");
        Restart();Drop();gc.isSoftPaused=true;F4();Check(ground.Count==1,"游戏暂停时不捡");
        gc.isSoftPaused=false;p.isSleeping=true;Step();Check(ground.Count==1,"睡眠暂停");
        p.isSleeping=false;p.netDownedFlag=true;Step();p.netDownedFlag=false;Step();Check(ground.Count==1,"倒地恢复需要重新开启");
        Restart(client:true);Drop();F4();Check(ground.Count==1,"客机拒绝步行写入");
        Restart();F4();GameController.instance=new();Drop();Step();
        Check(ground.Count==1,"人物切换后不开启自动拾取");
    }
    static void Guards()
    {
        void Skip(string label,Action<BasicItem> change)
        {
            Restart();Board();var drop=Drop();change(drop);F4();
            Check(ground.Count==1 && box.itemList.Count==0 && bag.itemList.Count==0 && !SystemNotificationPanel.Last.Contains("异常"),label);
        }
        Skip("不同楼层",b=>b.itemData.zLevel=1);
        Skip("不同地表",b=>b.standVz=2);
        Skip("部署物品",b=>b.itemData.deployedFlag=true);
        Skip("在空中",b=>b.gameObject.AddComponent<DropEffect>().onGround=false);
        Skip("刚刚生成",b=>b.initTime=Time.time);
        Skip("附着物品",b=>b.stuckHost=new object());
        Skip("不可存储液体",b=>b.itemData.unsavable=true);
        Skip("炮塔占位物",b=>b.itemData.shell=true);
        Skip("宠物已认领",b=>PetSystem.groundItemClaims[b.itemData]=true);
        Skip("宠物待用物品",b=>PetSystem.activePets.Add(new(){pendingToyItem=b}));
        Skip("被集装箱壁阻挡",b=>NearbyItemInventoryPanel.blocked=true);
        Skip("禁用对象",b=>b.gameObject.activeInHierarchy=false);
        Skip("物品缺失模组",b=>b.itemAttr.isMissingMod=true);
        Skip("超出房车半径",b=>b.transform.position=new(6.01f,0));
        Skip("内部还有物品的容器",b=>b.itemData.inventoryData=new(){itemList=new(){new ItemData()}});
        Skip("库存锁定",b=>box.isLocked=true);
        Skip("库存类别限制",b=>box.featureAllowed=false);
        Skip("车尾已满",b=>box.maxSlots=0);
        Skip("房车未加载",b=>car.gameObject.activeInHierarchy=false);
    }
    static void Routes()
    {
        Restart(defaults.Replace("Foot=材料","Foot=医疗"));Board();Drop(220,"Food");Drop(0,x:6,n:4);F4();
        Check(box.itemList.Single().itemNumberFloat==4 && bag.itemList.Count==0 && ground.Count==1,"乘车只用房车名单，整组入车尾");
        Leave();Step();Check(bag.itemList.Count==0,"离座缓冲");
        Step(1);Check(bag.itemList.Single().itemId==220,"步行自动切回角色名单");
        Restart();Board();F4();Leave();VehicleState(inside:true);p.transform.position=new(100,0);
        car.transform.position=new(20,0);Drop(0,x:24);Drop(2,x:101);Step();
        Check(box.itemList.Single().itemId==0 && bag.itemList.Count==0 && ground.Single().itemData.itemId==2,"进舱按车体位置拾取");
        Restart();VehicleState(inside:true);Drop();F4();Check(box.itemList.Count==1,"从车厢中启用");
        Restart();VehicleState(inside:true);car.m_rigidbody=new();car.m_rigidbody.transform.position=new(32,0);
        var oldSpot=Drop();Drop(x:32);F4();
        Check(ground.Count==1 && ground.Contains(oldSpot) && box.itemList.Count==1,"人在舱内只拾取实际车身附近物品");
        Restart(defaults.Replace("RV=材料","RV="));Board();Drop();F4();
        Check(ground.Count==1 && bag.itemList.Count==0,"房车名单清空后不改塞背包");
        Restart();Board();car.vehicleData.inventoryData=null;Drop();F4();
        Check(ground.Count==1 && bag.itemList.Count==0,"储物不可用不退回角色");
        Restart(client:true);Board();Drop();F4();
        Check(box.itemList.Count==0 && ground.Count==1 && NetItemSync.releases==0,"客机拒绝车辆写入");
        Leave();F4();Check(ground.Count==1,"客机拒绝步行写入");
        Restart(host:true);NetVehicleSync.instance.m_idByData.Add(car.vehicleData,10);
        NetVehicleSync.instance.seats.passengers.Add(2);Drop();F4();
        Check(box.itemList.Count==1 && bag.itemList.Count==0 && NetItemSync.releases==1,"房主坐副驾，座位表识别，释放地面同步");
        Restart(host:true);NetVehicleSync.instance.m_idByData.Add(car.vehicleData,10);
        NetVehicleSync.instance.seats.passengers.Add(42);Drop();F4();Check(bag.itemList.Count==1,"其他玩家在车上，本人仍走步行规则");
        Restart(host:true);Board();F4();NetworkManager.isHost=false;Drop();Step();Check(ground.Count==1,"失去房主权限后停用");
        Restart();Board();F4();GameController.instance=new();Drop();Step();Check(ground.Count==1,"切换角色后不开启");
    }
    static void Transactions()
    {
        Restart();Board();box.itemList.Add(new(){itemNumberFloat=8});box.maxSlots=1;Drop(n:2);F4();
        Check(box.itemList.Single().itemNumberFloat==10 && ground.Count==0,"已满储物仍可整组合并");
        Restart();Board();box.itemList.Add(new(){itemNumberFloat=9});box.maxSlots=1;Drop(n:2);F4();
        Check(box.itemList.Single().itemNumberFloat==9 && ground.Single().itemData.itemNumberFloat==2,"堆叠只剩一格不拆组");
        Restart();Board();box.partialMerge=true;box.itemList.Add(new(){itemNumberFloat=3});Drop(n:3);F4();
        Check(box.itemList.Single().itemNumberFloat==3 && ground.Single().itemData.itemNumberFloat==3,"部分堆叠恢复原数量");
        Restart();Board();box.partial=true;Drop(n:3);F4();Check(ground.Single().itemData.itemNumberFloat==3 && box.itemList.Count==0,"部分落位撤销新增副本");
        Restart();Board();box.throwAfterAdd=true;Drop();F4();Check(box.itemList.Count==0 && ground.Count==1,"写入后抛出异常回滚");
        Restart();Board();gc.noOp=true;Drop();F4();Check(ground.Count==1 && box.itemList.Count==0,"地面删除无效撤回入库");
        Restart();Board();gc.failBefore=true;Drop();F4();Check(ground.Count==1 && box.itemList.Count==0,"移除前异常");
        Restart();Board();gc.failAfter=true;Drop();F4();Check(ground.Count==0 && box.itemList.Count==1,"移除后异常保留最后一份");
        Restart(host:true);Board();NetItemSync.throwSync=true;Drop();F4();Check(ground.Count==1 && box.itemList.Count==0,"房主释放失败撤销入库");
        Restart();Board();var d=Drop();ground.Add(d);F4();Check(box.itemList.Count==1,"同一掉落最多入库一次");
        Restart();Board();var taken=Drop();box.afterInsert=()=>ground.Remove(taken);F4();
        Check(box.itemList.Count==0,"同帧被其他逻辑取走，撤销临时入库");
        Restart();Board();Drop();var later=Drop(2,x:2);box.afterInsert=()=>ground.Remove(later);F4();
        Check(box.itemList.Single().itemId==0,"同帧后续掉落离开地面清单，跳过旧引用");
        Restart();Board();box.itemList.Add(new(){itemNumberFloat=8});box.itemList.Add(new(){itemNumberFloat=8});
        Drop(n:4);F4();Check(box.itemList.Count==2 && box.itemList.All(i=>i.itemNumberFloat==10) && ground.Count==0,"分布在两个堆的余量足够");
        Restart();Board();Drop();F4();F4();Leave();Drop(2);F4();
        Check(bag.itemList.Count==1 && box.itemList.Count==1,"下车后重新开启不沿用坐车状态");
        Restart();Board();F4();detach.Invoke(null,null);Drop();Step();Check(ground.Count==1 && box.itemList.Count==0,"卸载后移除更新挂钩");
    }
    static void UiSettings()
    {
        const BindingFlags inst=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        var panel=shipping.Assembly.GetType("ZedAutoPickup.PanelRules",true);
        File.WriteAllText(settings,"# test comment\n"+defaults);
        object Draft()=>Activator.CreateInstance(panel,inst,null,new object[]{settings,typeof(KeyCode)},null);
        var d=Draft();
        var groups=(HashSet<string>[])panel.GetField("Selected",inst).GetValue(d);
        var bodies=(bool[])panel.GetField("Bodies",inst).GetValue(d);
        var extra=(string[])panel.GetField("Extra",inst).GetValue(d);
        groups[0].Add("医疗");bodies[0]=false;extra[0]="29";
        panel.GetMethod("Duplicate",inst).Invoke(d,null);
        panel.GetMethod("Reset",inst).Invoke(d,new object[]{0,true});
        panel.GetMethod("Save",inst).Invoke(d,null);
        var s=new Settings(settings,typeof(KeyCode));
        Check(s.Foot.Groups.SetEquals(new[]{"材料"})&&s.RV.Groups.SetEquals(new[]{"材料","医疗"}),"面板复制、仅材料互相独立");
        Check(!s.Foot.Corpses && !s.RV.Corpses && s.RV.Allow.Contains(29) && !s.Foot.Allow.Any(),"面板独立保存搜尸、ID");
        Check(s.RV.Radius==6&&s.Foot.Radius==2.5f,"复制时保留各自半径");
        Check(File.ReadAllText(settings).Contains("# test comment"),"面板保留说明注释");
        bool rejected=false;
        try{panel.GetMethod("Save",inst).Invoke(d,null);}catch(TargetInvocationException){rejected=true;}
        Check(rejected,"冲突的配置更新禁止覆盖");
        d=Draft();
        ((string[])panel.GetField("Extra",inst).GetValue(d))[0]="x";
        rejected=false;string before=File.ReadAllText(settings);
        try{panel.GetMethod("Save",inst).Invoke(d,null);}catch(TargetInvocationException){rejected=true;}
        Check(rejected && File.ReadAllText(settings)==before,"无效 ID 不会破坏原配置");
    }
    public static int Main(string[] args)
    {
        const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Static;
        bool late=args.Length==4 && args[3]=="--late-rv";
        if(args.Length!=2 && args.Length!=3 && !late)
            throw new ArgumentException("PickupTests.dll ZedAutoPickup.dll Pickup.ini [ZedMobileBase.dll [--late-rv]]");
        ConfigureVehicle(args.Length==3?args[2]:null);
        defaults=File.ReadAllText(args[1]);
        settings=Path.Combine(AppContext.BaseDirectory,"scenario-"+Guid.NewGuid().ToString("N")+".ini");
        shipping=Assembly.LoadFrom(Path.GetFullPath(args[0])).GetType("ZedAutoPickup.Plugin",true);
        attach=shipping.GetMethod("Attach",flags);detach=shipping.GetMethod("Detach",flags);
        try
        {
            if(late)DelayedVehicleScenarios(args[2]);
            else
            {
                OptionalVehicleScenarios();
                Classifications();OnFoot();
                HiddenGroundScenarios();
                if(WithRV){Guards();Routes();Transactions();}
                CorpseScenarios();
                UiSettings();
                ItemSelectionScenarios();
                PanelLayoutScenarios();
            }
            AssertVehicleTypes();
            Console.WriteLine((late?"RV late":WithRV?"RV present":"No RV")+" - "+passed+" offline checks passed, shipping DLL with mock runtime. No Unity or multiplayer session.");
            return 0;
        }
        finally
        {
            detach.Invoke(null,null);
            if(File.Exists(settings))File.Delete(settings);
        }
    }
}
