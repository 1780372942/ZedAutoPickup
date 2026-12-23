using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using UnityEngine;
using ZedAutoPickup;
using ZedZone.Net;

public sealed class CharacterInput
{
    public static CharacterInput instance { get; }=new();
    public bool isInputingText;
}

internal static partial class Scenarios
{
    static Action<BasicVehicle,bool,bool,bool> setVehicle;
    static bool WithRV=>setVehicle!=null;

    static void ConfigureVehicle(string path)
    {
        // A real DLL boundary keeps the control process free of all mod types.
        // Avoid even a compile-time reference from the host to this fixture.
        if(path!=null)
        {
            var assembly=Assembly.LoadFrom(Path.GetFullPath(path));
            if(assembly.GetName().Name!="ZedMobileBase")throw new ArgumentException("Expected ZedMobileBase.dll");
            var set=assembly.GetType("ZedMobileBase.Fixture",true).GetMethod("Set");
            setVehicle=set.CreateDelegate<Action<BasicVehicle,bool,bool,bool>>();
        }
        AssertVehicleTypes();
    }
    static void AssertVehicleTypes()
    {
        // Metadata inspection avoids loading Unity dependencies just to list
        // the types defined by the real plugin.
        static bool HasVehicleTypes(Assembly a)
        {
            if(a.IsDynamic)return a.GetTypes().Any(t=>t.Namespace=="ZedMobileBase");
            if(string.IsNullOrEmpty(a.Location))return a.GetType("ZedMobileBase.RvInterior",false)!=null;
            using var stream=File.OpenRead(a.Location);
            using var image=new PEReader(stream);
            var reader=image.GetMetadataReader();
            foreach(var handle in reader.TypeDefinitions)
                if(reader.StringComparer.Equals(reader.GetTypeDefinition(handle).Namespace,"ZedMobileBase"))return true;
            return false;
        }
        var assemblies=AppDomain.CurrentDomain.GetAssemblies();
        bool assembly=assemblies.Any(a=>a.GetName().Name=="ZedMobileBase");
        bool types=assemblies.Any(HasVehicleTypes);
        Check(assembly==WithRV && types==WithRV,WithRV?"独立房车模拟程序集已加载":"本进程没有房车程序集或模拟类型");
    }
    static void VehicleState(bool inside=false,bool transition=false,bool busy=false)
        =>setVehicle?.Invoke(car,inside,transition,busy);

    static void DelayedVehicleScenarios(string path)
    {
        Restart(defaults.Replace("RV=材料","RV=医疗"));
        const BindingFlags flags=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
        var available=shipping.GetProperty("RVAvailable",flags)??throw new MissingMemberException("Plugin.RVAvailable");
        var collector=shipping.GetField("collector",flags)??throw new MissingFieldException("Plugin.collector");
        var original=collector.GetValue(null);
        var world=gc;
        var player=p;
        Check(original!=null && available.GetValue(null) is false,"挂接后尚未加载房车，房车功能不可用");
        var wood=Drop();var medicine=Drop(220,"Food",n:2);F4();
        Check(wood.pickupCalls==1 && bag.itemList.Single()==wood.itemData && ground.Single()==medicine &&
            box.itemList.Count==0,"房车加载前 F4 按步行名单收取材料，医疗物品留地");
        Board();var material=Drop(2);Step();
        Check(ground.Count==2 && ground.Contains(medicine) && ground.Contains(material) &&
            bag.itemList.Single()==wood.itemData && box.itemList.Count==0,"未加载房车时上车暂停拾取");

        ConfigureVehicle(path);
        VehicleState();
        var mod=AppDomain.CurrentDomain.GetAssemblies().Single(a=>a.GetName().Name=="ZedMobileBase");
        Check(mod.GetType("ZedMobileBase.Plugin",true).GetProperty("Instance",flags).GetValue(null)!=null,
            "驾驶期间加载独立房车程序集和实例");
        // Discovery uses TickCount64. Let the Harmony update do the first post-load
        // scan, since even reading RVAvailable could otherwise trigger discovery.
        System.Threading.Thread.Sleep(1600);
        Step(1.6f);
        Check(box.itemList.Count==1 && box.itemList[0].itemId==220 && box.itemList[0].itemNumberFloat==2 &&
            medicine.pickupCalls==0 && ground.Single()==material && bag.itemList.Single()==wood.itemData,
            "无需重按 F4，自动按房车名单将整组医疗物品只收进车尾");
        Check(available.GetValue(null) is true && ReferenceEquals(world,gc) && ReferenceEquals(player,p) &&
            ReferenceEquals(original,collector.GetValue(null)),"同一存档、角色和拾取器识别后加载的房车");
        Leave();VehicleState(inside:true);
        p.transform.position=new(100,0);car.transform.position=new(20,0);
        Drop(220,"Food",x:21);var nearPlayer=Drop(220,"Food",x:101);Step();
        Check(box.itemList.Sum(i=>i.itemNumberFloat)==3 && ground.Count==2 && ground.Contains(nearPlayer) &&
            ground.Contains(material) && bag.itemList.Single()==wood.itemData,"延迟加载后进舱仍只收车身附近物品到车尾");
        VehicleState();p.transform.position=new(0,0);Step();Step(1);
        Check(bag.itemList.Contains(material.itemData) && ground.Single()==nearPlayer &&
            box.itemList.Sum(i=>i.itemNumberFloat)==3,"离开后加载的房车，恢复步行规则且车尾数量不变");
    }

    static void OptionalVehicleScenarios()
    {
        // settings is a newly allocated per-process path, never the supplied INI.
        if(File.Exists(settings))throw new IOException("Expected a fresh scenario path");
        attach.Invoke(null,new object[]{settings});
        Check(File.Exists(settings),"首次加载自动创建独立配置");
        Check(File.ReadAllText(settings).Replace("\r","").TrimEnd()==defaults.Replace("\r","").TrimEnd(),
            "发布 DLL 生成的配置与文档样例一致");
        var initial=new Settings(settings,typeof(KeyCode));
        Check(initial.Foot.Groups.SetEquals(new[]{"材料"}) && initial.Foot.Corpses && initial.Foot.Radius==2.5f &&
            initial.RV.Groups.SetEquals(new[]{"材料"}) && initial.RV.Corpses && initial.RV.Radius==6 && initial.Key=="F4",
            "首次创建的配置同时保留步行与房车规则");
        const BindingFlags flags=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
        var availability=shipping.GetProperty("RVAvailable",flags)??throw new MissingMemberException("Plugin.RVAvailable");
        Check((bool)availability.GetValue(null)==WithRV,"发布 DLL 判定房车可用性 "+WithRV);
        Check(!shipping.Assembly.GetReferencedAssemblies().Any(a=>a.Name=="ZedMobileBase"),
            "发布 DLL 不直接依赖房车程序集");
        Check(shipping.Assembly!=typeof(Scenarios).Assembly && shipping.Assembly.GetName().Name=="ZedAutoPickup",
            "Harmony 接入的是独立编译的正式插件");

        Restart(string.Join("\n",defaults.Split('\n').Where(l=>!l.StartsWith("RV"))));
        var isolated=Drop();F4();Step();
        Check(bag.itemList.Contains(isolated.itemData),"只保留人物设置也能拾取");
        Restart();var original=Drop();F4(KeyCode.LeftAlt);Step();
        Check(ground.Contains(original) && bag.itemList.Count==0,"Alt+F4 不会误开启自动拾取");
        CharacterInput.instance.isInputingText=true;F4();Step();
        Check(ground.Contains(original) && bag.itemList.Count==0,"输入文字时不响应拾取快捷键");
        CharacterInput.instance.isInputingText=false;F4(KeyCode.LeftShift);Step();
        Check(ground.Contains(original) && bag.itemList.Count==0,"Shift+F4 不会误开启自动拾取");
        F4();File.WriteAllText(settings,defaults.Replace("Foot=材料","Foot=医疗"));
        var second=Drop(2);Drop(220,"Food");F4(KeyCode.RightShift);Step();
        Check(bag.itemList.Contains(second.itemData) && ground.Single().itemData.itemId==220,
            "设置快捷键不触发关闭或重读");
        F4(KeyCode.RightControl);Step();
        Check(ground.Count==0 && bag.itemList.Last().itemId==220,"右 Ctrl+F4 读取新名单并保持开启状态");

        Restart(defaults.Replace("Foot=材料","Foot=").Replace("FootAllow=","FootAllow=29")
            .Replace("RV=材料","RV=医疗"));
        var part=Drop(29);Drop();Drop(220,"Food");F4();
        Check(bag.itemList.Single()==part.itemData && ground.Count==2 && box.itemList.Count==0,
            "人物单品名单不受房车配置影响");
        Restart();setVehicle?.Invoke(new BasicVehicle(),false,false,false);
        var wood=Drop();var corpse=Body();Board();F4();Step(1);
        Check(ground.Contains(wood) && box.itemList.Count==0 && bag.itemList.Count==0 && corpse.generateCalls==0,
            "普通车辆驾驶位不收地面掉落或尸体");
        F4(KeyCode.LeftControl);Step(1);
        Check(ground.Contains(wood) && box.itemList.Count==0 && bag.itemList.Count==0 && corpse.generateCalls==0,
            "重载配置不会把普通车绑定成房车");
        Leave();Step();Step(1);Step(1);
        Check(ground.Count==0 && bag.itemList.Sum(i=>i.itemNumberFloat)==2 && corpse.generateCalls==1 &&
            box.itemList.Count==0,"普通车下车后恢复步行拾取和搜尸");
        Restart(host:true);setVehicle?.Invoke(new BasicVehicle(),false,false,false);
        NetVehicleSync.instance.m_idByData.Add(car.vehicleData,10);
        NetVehicleSync.instance.seats.passengers.Add(2);Drop();F4();Step(1);
        Check(box.itemList.Count==0 && bag.itemList.Count==0 && ground.Count==1 && NetItemSync.releases==0,
            "普通车乘客不入库也不释放地面物品");
        if(!WithRV)return;
        Restart();Board();VehicleState(transition:true);Drop();F4();Step(1);
        Check(ground.Count==1 && box.itemList.Count==0 && bag.itemList.Count==0,"房车进出舱过场不操作物品");
        VehicleState(busy:true);Step(1);
        Check(ground.Count==1 && box.itemList.Count==0 && bag.itemList.Count==0,"原生车尾正在操作时不写入");
        VehicleState();Step(1);
        Check(ground.Count==0 && box.itemList.Count==1 && bag.itemList.Count==0,"车尾解除占用后收取");
        Restart();Board();var other=new BasicVehicle();
        setVehicle(other,true,false,false);Drop();F4();
        Check(ground.Count==1 && box.itemList.Count==0 && other.vehicleData.inventoryData.itemList.Count==0 &&
            bag.itemList.Count==0,"驾驶位与生活舱所属车辆不一致时暂停");
        Leave();setVehicle(null,true,false,false);Step(1);
        Check(ground.Count==1 && bag.itemList.Count==0,"进舱车辆尚未加载时不退回人物背包");
        VehicleState(inside:true);Step(1);
        Check(ground.Count==0 && box.itemList.Count==1 && bag.itemList.Count==0,"生活舱重新确认车体后恢复");
    }
}
