#if GAME
using System;
using UnityEngine;

namespace ZedAutoPickup;

internal static partial class Desk
{
    static void Sidebar()
    {
        for(int a=0;a<4;a++)Fill(23+(a%2)*13,31+(a/2)*13,10,10,a==3?Gold:Mint);
        Text(59,18,133,48,"白名单设置",20,White,true);
        Fill(20,77,156,1,Border);
        var collector=Plugin.collector;
        bool on=collector?.Enabled==true;
        Text(23,93,101,30,"拾取状态",15,Muted);
        Text(104,93,70,30,on?"已开启":"已关闭",15,on?Mint:Muted,true,2);
        if(Btn(20,132,156,40,on?"关闭拾取":"开启拾取",on?Row:Deep,on?White:Mint))
        {
            var gc=R.Opt(R.Find("GameController"),"instance");
            if(collector==null || R.Opt(gc,"playerCharacter")==null || R.Opt(gc,"initFinishFlag") is false)
                Feedback("进入存档后可切换自动拾取");
            else if(dirty)Feedback("请先保存白名单，再切换自动拾取");
            else{collector.ToggleRequested=true;Close();return;}
        }
        if(Over(20,132,156,40))hint="切换拾取状态并返回游戏";
        Fill(20,192,156,1,Border);
        Text(23,204,152,32,"当前清单",14,Muted);
        for(int i=0;i<(hasRV?2:1);i++)
        {
            bool selected=who==i;
            int y=245+i*56;
            if(Btn(17,y,162,45,i==0?"人物背包":"房车储物",selected?Deep:Row,selected?Mint:White,16) && !selected)
            {
                who=i;itemPage=0;
                Feedback(i==0?"正在编辑人物清单":"正在编辑房车清单");
            }
            if(who==i)Fill(17,y,3,45,Mint);
        }
        int top=hasRV?364:308;
        Text(22,top,157,27,who==0?"步行时放入背包":"在车上时放入车尾",14,Muted);
        if(hasRV)Text(22,top+27,157,27,"两份清单分别生效",14,Muted);
        else
        {
            Mark(23,361,true);
            Text(53,355,122,30,"已全部选中",14,Mint);
            Mark(23,398,false,true);
            Text(53,392,122,30,"已部分选中",14,Gold);
        }
        Fill(20,444,156,1,Border);
        Text(23,455,155,32,"快捷键",14,Muted);
        string key=Shortcut;
        string[] keys={key,"Shift+"+key,"Ctrl+"+key,"Esc"};
        string[] actions={"开关拾取","开关面板","重读配置","返回"};
        for(int i=0;i<4;i++)
        {
            int y=492+i*31;
            var caption=keys[i].Replace("Keypad","Num").Replace("Alpha","");
            Text(22,y,88,27,caption,caption.Length>9?11:14,Mint,true);
            Text(109,y,66,27,actions[i],14,White,false,2);
            if(Over(20,y,155,29))hint=keys[i]+"   "+actions[i];
        }
        Text(21,624,161,24,"打开面板不会暂停",13,Gold);
    }
    static readonly string[] examples={"木材、石块、布","机械与枪械零件","工具与维修用品","轮胎、电瓶",
        "电池与燃料","作物种子、肥料","食物与饮品","绷带、药品","枪械、近战武器","子弹、箭、弹匣","衣物、护具","陷阱、炮塔",
        "家具与营地用品","宠物用品","可收取的容器","已知特殊物品"};
    static bool SaveRules()
    {
        try
        {
            rules.ValidateIds();
            rules.Save();
            rules=new PanelRules(Plugin.ConfigPath,typeof(KeyCode));
            dirty=false;
            if(Plugin.collector?.Reload()==true)
            {
                Feedback(hasRV?"人物和房车清单已保存并应用":"人物清单已保存并应用");
                return true;
            }
            Feedback("已保存。当前无法应用，请重读配置或重启游戏");
        }
        catch(Exception ex){Feedback(ex.GetBaseException().Message);}
        return false;
    }
    static void Whitelist()
    {
        if(rules==null)
        {
            Text(224,170,738,45,"无法读取拾取配置",22,Gold,true);
            Text(224,226,738,37,readError,15);
            Text(224,268,738,36,"请检查 BepInEx/config/ZedAutoPickup/Pickup.ini",15,Muted);
            if(Btn(224,328,156,40,"重新读取",Deep,Mint))LoadRules();
            return;
        }
        Fill(224,71,738,40,Panel);
        Text(238,71,217,40,who==0?"人物背包":"房车储物",17,White,true);
        bool body=rules.Bodies[who];
        if(Btn(446,71,209,40,body?"自动搜怪物尸体    开":"自动搜怪物尸体    关",body?Deep:Row,body?Mint:Muted))
        {rules.Bodies[who]=!body;dirty=true;}
        if(Over(446,71,209,40))hint="只从怪物尸体里收取已选物品，跳过玩家、人类和动物。";
        float max=who==0?5:12;
        float radius=rules.Radius[who];
        Text(676,71,90,40,"拾取半径",15,Muted);
        if(Btn(764,71,48,40,"−",Row,radius<=1?Muted:White,20))radius=Math.Max(1,radius-0.5f);
        Text(812,71,102,40,radius.ToString("0.##"),17,White,true,1);
        if(Btn(914,71,48,40,"+",Row,radius>=max?Muted:White,19))radius=Math.Min(max,radius+0.5f);
        if(radius!=rules.Radius[who]){rules.Radius[who]=radius;dirty=true;}
        if(Over(673,71,289,40))hint="拾取半径可调范围  1 至 "+max+"，每次调整 0.5。";
        try
        {
            if(advanced)ManualIds();
            else{rules.ValidateIds();if(itemGroup==null)GroupGrid();else ItemGrid();}
        }
        catch(FormatException ex){advanced=true;Feedback(ex.Message);}
        if(Btn(790,553,172,40,"保存并应用",Mint,Ink))SaveRules();
    }
}
#endif
