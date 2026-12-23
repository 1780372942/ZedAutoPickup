using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ZedAutoPickup;
using UnityEngine;

internal static partial class Scenarios
{
    // Deliberately separate from the ItemManager used by the shipping-DLL pickup tests.
    sealed class TestItemSource
    {
        public static TestItemSource instance;
        public static int registryVersion;
        public List<ItemAttr> itemList=new();
        public Dictionary<int,ItemAttr> itemAttrDic=new();
    }
    sealed class DisplayAttr : ItemAttr
    {
        public bool hiddenItem;
        public string ItemName { get; set; }
        public string itemName_Runtime { get; set; }
        public string ItemName_EN { get; set; }
    }
    static TestItemSource SampleItems()
    {
        var source=new TestItemSource();
        source.itemList.AddRange(new ItemAttr[]{
            new(){itemId=29,itemName="旧名称"},
            new(){itemId=400,itemType="RangedWeapon",itemName="AR-15"},
            new DisplayAttr{itemId=0,hiddenItem=true,ItemName="Wood",itemName="木材"},
            new(){itemId=2,itemName="石块"},
            new(){itemId=35,itemName="弹簧"},
            new(){itemId=220,itemType="Food",itemName="绷带"},
            new(){itemId=30,itemName="已移除物品"},
            new(){itemId=-1,itemName="无效"},null
        });
        source.itemAttrDic[29]=new DisplayAttr{itemId=29,ItemName="Parts",itemName_Runtime="<color=#ffaa00>精密</color>零件"};
        source.itemAttrDic[30]=new(){itemId=30,isMissingMod=true};
        source.itemAttrDic[1800003200]=new(){itemId=1800003200,itemType="Backpack",modGuid="test.solar",itemName="太阳能背包"};
        source.itemAttrDic[70001]=new(){itemId=70001,itemType="NewType",itemName="零件\t样品\n一"};
        source.itemAttrDic[70002]=new DisplayAttr{itemId=70002,itemType="NewType",ItemName="MissingMod-X",ItemName_EN="null"};
        return source;
    }

    static void ItemSelectionScenarios()
    {
        string folder=Path.Combine(AppContext.BaseDirectory,"item-book-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string path=Path.Combine(folder,"Pickup.ini"),tsv=Path.Combine(folder,"Items.tsv");
        try
        {
            File.WriteAllText(path,defaults);
            var book=new ItemBook();
            TestItemSource.instance=null;
            TestItemSource.registryVersion=1;
            book.Refresh(typeof(TestItemSource),folder,0);
            Check(!book.Ready && !File.Exists(tsv),"物品管理器未就绪不生成空目录");
            TestItemSource.instance=SampleItems();
            book.Refresh(typeof(TestItemSource),folder,1,true);
            PickItem Row(int id)=>book.All.Single(x=>x.Id==id);
            Check(book.Ready && book.All.Select(x=>x.Id).SequenceEqual(new[]{0,2,29,35,220,400,70001,70002,1800003200}),
                "列表与注册表合并按编号排序，去除重复、空值、负数和缺失模组");
            Check(Row(0).Name=="木材" && Row(0).Group=="材料","保留隐藏的零号木材并优先采用中文名称");
            Check(Row(29).Name=="精密零件" && Row(29).Group=="零件","注册表覆盖旧记录，去除富文本标记");
            Check(Row(70002).Name=="物品 #70002" && Row(70001).Group==ItemBook.Unknown,
                "未知类型保留在未分类，缺名显示编号");
            Check(Row(1800003200).Group=="装备" && Row(1800003200).Matches("18000032"),
                "仅在注册表中的大编号模组物品可搜索");
            Check(Row(400).Matches("ar-15") && Row(29).Matches("精密") && !Row(0).Matches("精密") &&
                book.All.All(x=>x.Matches("")),"兼容中文、英文大小写和空搜索");
            Check(book.ByGroup.Count==Categories.Names.Length+1 && book.ByGroup["宠物"].Length==0 &&
                book.ByGroup.Values.SelectMany(x=>x).OrderBy(x=>x.Id).SequenceEqual(book.All),
                "包含空分类和未分类，每件物品只出现一次");
            string[] lines=File.ReadAllLines(tsv,new UTF8Encoding(false,true));
            Check(lines[0]=="# ID\t分类\t名称" && lines.Length==book.All.Length+1 &&
                lines.Skip(1).SequenceEqual(book.All.Select(x=>$"{x.Id}\t{x.Group}\t{x.Name}")),
                "TSV 标题、顺序及每行内容与界面目录一致");
            Check(lines.Skip(1).All(x=>x.Split('\t').Length==3) && lines.Contains("70001\t未分类\t零件 样品 一"),
                "TSV 名称中的换行和制表符不产生额外行列");
            ItemDraftScenarios(book,path);
            ItemRefreshScenarios(book,folder,tsv);
            Check(!Directory.EnumerateFiles(folder,"*.tmp").Any(),"物品表和白名单保存后不残留临时文件");
        }
        finally
        {
            TestItemSource.instance=null;
            TestItemSource.registryVersion=0;
            File.Delete(path);
            File.Delete(tsv);
            Directory.Delete(folder);
        }
    }

    static void ItemDraftScenarios(ItemBook book,string path)
    {
        PanelRules Open()=>new PanelRules(path,typeof(KeyCode));
        var rules=Open();
        PickItem Row(int id)=>book.All.Single(x=>x.Id==id);
        bool On(int i,int id)=>rules.IsChecked(i,Row(id));
        void Toggle(int i,int id,bool value)=>rules.SetItems(i,book,new[]{Row(id)},value);
        int[] Checked(int i)=>book.All.Where(x=>rules.IsChecked(i,x)).Select(x=>x.Id).ToArray();
        Check(Checked(0).SequenceEqual(new[]{0,2}) && Checked(1).SequenceEqual(new[]{0,2}),
            "初始双档按材料分类显示单品勾选");
        Toggle(0,0,false);
        Check(!On(0,0) && On(0,2) && On(1,0) && rules.Deny[0]=="0","取消单个材料只写本档排除编号");
        Toggle(0,0,true);
        Check(On(0,0) && rules.Deny[0]=="" && rules.Extra[0]=="","恢复组内单品不留下冗余编号");
        Toggle(0,29,true);Toggle(0,29,true);
        Check(On(0,29) && !On(0,35) && !On(1,29) && rules.Extra[0]=="29",
            "分类未选时重复勾选单个零件不扩大范围或重复编号");
        rules.SetGroup(0,book,"零件",true);
        Check(On(0,29) && On(0,35) && rules.Selected[0].Contains("零件") && rules.Extra[0]=="",
            "零件全选合并已有单品");
        Toggle(0,35,false);Toggle(0,29,false);
        Check(!rules.Selected[0].Contains("零件") && rules.Deny[0]=="" && On(0,0),
            "逐件取消到最后一项自动清除该分类及其排除项");
        Toggle(0,35,true);rules.SetGroup(0,book,"零件",false);
        Check(!On(0,35) && rules.Extra[0]=="","取消分类清除该类的单独允许项");
        rules.SetItems(0,book,book.All.Where(x=>x.Matches("零件")),true);
        Check(Checked(0).SequenceEqual(new[]{0,2,29,70001}) && rules.Extra[0]=="29,70001",
            "搜索结果跨零件与未分类批量勾选，忽略未命中物品");
        rules.SetItems(0,book,book.All.Where(x=>x.Id==0||x.Id==70001),false);
        Check(Checked(0).SequenceEqual(new[]{2,29}) && rules.Deny[0]=="0" && rules.Extra[0]=="29",
            "跨组取消同时处理整类排除和单独允许");
        rules.SetGroup(0,book,ItemBook.Unknown,true);
        Check(!rules.Selected[0].Contains(ItemBook.Unknown) && rules.Extra[0]=="29,70001,70002",
            "未分类全选只写当前编号，不写无效分类");
        rules.SetGroup(0,book,ItemBook.Unknown,false);
        Check(rules.Extra[0]=="29" && !On(0,70002),"取消未分类不影响其他组的单品");
        Toggle(0,1800003200,true);Toggle(0,70002,true);
        rules.Bodies[0]=false;rules.Radius[0]=3.25f;rules.Radius[1]=7.5f;
        rules.Duplicate();
        Check(Checked(1).SequenceEqual(Checked(0)) && rules.Radius[1]==7.5f && !rules.Bodies[1],
            "复制到房车刷新已访问的单品状态，保留房车半径");
        rules.SetGroup(1,book,"材料",false);Toggle(1,29,false);Toggle(1,220,true);
        Check(Checked(0).SequenceEqual(new[]{2,29,70002,1800003200}) &&
            Checked(1).SequenceEqual(new[]{220,70002,1800003200}),"复制后双档增删互不串联");
        Check(Open().Extra[0]=="","未保存的操作不写入磁盘");
        rules.Save();rules=Open();
        Check(Checked(0).SequenceEqual(new[]{2,29,70002,1800003200}) &&
            Checked(1).SequenceEqual(new[]{220,70002,1800003200}) &&
            rules.Radius[0]==3.25f && rules.Radius[1]==7.5f && !rules.Bodies[0] && !rules.Bodies[1],
            "重开保留单品、排除、半径及两档搜尸设置");
        var runtime=new Settings(path,typeof(KeyCode));
        var source=TestItemSource.instance;
        bool Agrees(int i,Profile profile)=>book.All.All(item=>{
            var attr=source.itemAttrDic.GetValueOrDefault(item.Id) ?? source.itemList.First(a=>a?.itemId==item.Id);
            return profile.Match(item.Id,attr)==rules.IsChecked(i,item);
        });
        Check(Agrees(0,runtime.Foot) && Agrees(1,runtime.RV),"全部物品的运行时匹配结果与重开面板一致");
        string saved=File.ReadAllText(path);
        Restart(saved);Drop(0);Drop(29);Drop(220,"Food");F4();
        Check(bag.itemList.Single().itemId==29,"发布 DLL 按保存的步行名单排除木材、单捡零件");
        Restart(saved);Board();Drop(0);Drop(29);Drop(220,"Food");F4();
        if(WithRV)Check(box.itemList.Single().itemId==220 && bag.itemList.Count==0,"发布 DLL 切到房车档仅入库医疗品");
        else Check(box.itemList.Count==0 && bag.itemList.Count==0 && ground.Count==3,
            "没有房车时保留的房车单品设置不会生效");
        rules.Reset(0,false);
        Check(Checked(0).Length==0 && rules.Deny[0]=="" && rules.Extra[0]=="" && On(1,220),
            "清空步行档同时清除正反例外，不影响房车档");
        rules.Reset(1,false);rules.Save();rules=Open();
        Check(Checked(0).Length==0 && Checked(1).Length==0 && new Settings(path,typeof(KeyCode)).RV.Empty,
            "双档清空保存后重开仍为空");
        rules.Extra[0]="35， 0、29,29";rules.Deny[0]="29";
        Check(On(0,0) && On(0,35) && !On(0,29),"手填中英文分隔符、重复 ID 和排除优先");
        Toggle(0,29,true);
        Check(rules.Extra[0]=="0,29,35" && rules.Deny[0]=="" && On(0,29),"手填后单勾解除冲突并按数字排序");
        rules.Extra[0]="0,bad";
        bool refused=false;
        try{Toggle(0,220,true);}catch(FormatException){refused=true;}
        Check(refused && rules.Extra[0]=="0,bad" && Open().Extra[0]=="","错误的手填内容阻止勾选操作且不破坏已保存规则");
        rules.Extra[0]="0";rules.Deny[1]="2147483648";refused=false;
        try{rules.ValidateIds();}catch(FormatException){refused=true;}
        Check(refused && On(0,0),"双档校验拦截另一档超出整数范围的编号，步行勾选仍有效");
        rules.Deny[1]="";rules.ValidateIds();
        Check(Checked(1).Length==0 && On(0,0),"纠正错误编号后可重新读取两个档位");
    }

    static void ItemRefreshScenarios(ItemBook book,string folder,string tsv)
    {
        var source=TestItemSource.instance;
        var rules=new PanelRules(Path.Combine(folder,"Pickup.ini"),typeof(KeyCode));
        rules.SetGroup(0,book,"材料",true);rules.SetGroup(0,book,ItemBook.Unknown,true);
        void Refresh(float now,bool force=false)=>book.Refresh(typeof(TestItemSource),folder,now,force);
        int version=book.Version;
        Refresh(5);
        Check(book.Version==version,"未变化的目录不会重复更新版本");
        source.itemList.Add(new(){itemId=3,itemName="铁矿石"});
        source.itemAttrDic[70003]=new(){itemId=70003,itemType="FutureType",itemName="新模组样品"};
        Refresh(6);
        Check(book.Version==version && book.All.All(x=>x.Id!=3),"短时间内复用目录快照");
        Refresh(9);
        Check(book.Version>version && rules.IsChecked(0,book.All.Single(x=>x.Id==3)) &&
            !rules.IsChecked(0,book.All.Single(x=>x.Id==70003)),"新材料继承整类勾选，新未分类物品不继承旧编号");
        version=book.Version;
        source.itemAttrDic[70003]=new(){itemId=70003,itemType="RangedWeapon",itemName="模组步枪"};
        TestItemSource.registryVersion++;
        Refresh(13);
        Check(book.Version>version && book.ByGroup["武器"].Any(x=>x.Id==70003) &&
            book.ByGroup[ItemBook.Unknown].All(x=>x.Id!=70003) && File.ReadAllText(tsv).Contains("70003\t武器\t模组步枪"),
            "注册版本变更可刷新等长注册表，更新分组和 TSV");
        source.itemAttrDic[70003].itemName="改名步枪";
        Refresh(13.1f,true);
        Check(book.All.Single(x=>x.Id==70003).Name=="改名步枪","手动刷新立即识别同编号改名");
        TestItemSource.instance=new TestItemSource{itemAttrDic=new(){[35]=new(){itemId=35,itemName="弹簧"}}};
        Refresh(17);
        Check(book.All.Single().Id==35 && File.ReadAllLines(tsv).Length==2 && book.ByGroup["武器"].Length==0,
            "切换管理器后仅用字典重建目录，清理旧分类与导出行");
        TestItemSource.instance=new TestItemSource{itemList=new(){new(){itemId=0,itemName="木材"}}};
        Refresh(21);
        Check(book.All.Single().Id==0 && book.ByGroup["材料"].Single().Name=="木材","仅有列表时仍能读取木材");
        File.Delete(tsv);Refresh(21.1f,true);
        Check(File.ReadAllLines(tsv).Last()=="0\t材料\t木材","强制刷新可补回缺失的物品导出表");
        TestItemSource.instance.itemList.Add(new(){itemId=1601,itemName="头部装饰"});
        TestItemSource.instance.itemList.Add(new(){itemId=1602,itemName="头部装饰"});
        Refresh(25);
        var hats=book.All.Where(x=>x.Matches("头部装饰")).ToArray();
        rules.SetItems(1,book,hats.Where(x=>x.Id==1602),true);
        Check(hats.Length==2 && !rules.IsChecked(1,hats[0]) && rules.IsChecked(1,hats[1]),
            "同名物品按各自编号独立选择");
        string Group(int id,string name,string kind="Material")=>Categories.Classify(
            new ItemAttr{itemId=id,itemName=name,itemType=kind,modGuid="test"},id);
        Check(Group(88101,"超频模组")=="零件" && Group(88106,"电磁轨道炮管")=="零件","工业模组炮管和升级件属于零件");
        Check(Group(973500,"武器调校器")=="工具" && Group(927618,"空间召唤枪","RangedWeapon")=="工具","调校和召唤设备归入工具");
        Check(Group(615564,"IV 级钛钨重型复合防弹板")=="装备" && Group(831580,"7.62x54mmR 弹壳")=="材料","防护插板归装备，空弹壳归材料");
        Check(Group(88101,"其他材料")=="材料" && Group(927618,"手枪","RangedWeapon")=="武器","编号相同但用途不同的模组物品不误用例外");
    }
}
