using BepInEx;
using BepInEx.Unity.IL2CPP;
using BepInEx.Logging;
using HarmonyLib;
using System;
using System.IO;
using System.Reflection;

[assembly: AssemblyVersion("1.0.1.0")]
[assembly: AssemblyFileVersion("1.0.1.0")]
[assembly: AssemblyTitle("更好用的自动拾取")]
[assembly: AssemblyDescription("ZED ZONE《更好用的自动拾取》，支持按分类和单件物品设置白名单，可与《末日房车》联动")]
namespace ZedAutoPickup;

[BepInPlugin(Id,"更好用的自动拾取","1.0.1")]
[BepInProcess("ZEDZONE.exe")]
[BepInDependency("zedzone.mobilebase.rv",BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin:BasePlugin
{
    internal const string Id="zedzone.autopickup.whitelist";
    static ManualLogSource log;
    internal static Collector collector;
    internal static string ConfigPath;
    internal static bool Editing=false;
    static Game game;
    static Cabin rv;
    static long scanAfter;
    internal static bool RVAvailable=>ResolveCabin()!=null;
    internal static bool Typing=>game?.Typing==true;
    internal static Cabin ResolveCabin()
    {
        if(game==null)return null;
        // The code loader can load Workshop assemblies after our Load().
        if(rv==null && Environment.TickCount64>=scanAfter)
        {
            scanAfter=Environment.TickCount64+1500;
            rv=Cabin.Find(game);
        }
        return rv;
    }
    static void EnsureConfig(string path)
    {
        if(File.Exists(path))return;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
        using var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);
        using var text=new StreamWriter(stream,new System.Text.UTF8Encoding(false));
        text.WriteLine(@"# 更好用的自动拾取   1.0.1   UTF-8
# F4 开关，Shift+F4 设置，Ctrl+F4 重新读取。修改 Key 后三个操作一起改。
# 默认每次进入游戏都关闭拾取。分类以逗号分隔，留空且 Allow 为空时不拾取。
# 材料,零件,工具,车配件,能源,种子,食品,医疗,武器,弹药,装备,防御,家居,宠物,容器,其他
# Allow 额外允许物品 ID，Deny 强制排除物品 ID。排除优先。Corpses 控制感染者搜尸。
Key=F4
Foot=材料
FootRadius=2.5
FootCorpses=true
FootAllow=
FootDeny=
# 以下规则仅在加载兼容的《末日房车》时生效，无需安装房车即可使用人物拾取。
RV=材料
RVRadius=6
RVCorpses=true
RVAllow=
RVDeny=");
    }
    static Harmony hooks;
    static int frame;
    static bool updating;
    internal static void Info(string message)=>log?.LogInfo(message);
    internal static void DebugLog(string message)=>log?.LogWarning(message);
    public override void Load()
    {
        log=Log;
        try
        {
            if(R.Find("RVAutoPickup.Plugin")!=null)
            {
                DebugLog("检测到整合版 RVAutoPickup，独立版不会重复运行。仅保留一种拾取插件后重启。");
                return;
            }
            Attach(Path.Combine(Paths.ConfigPath,"ZedAutoPickup","Pickup.ini"));
#if GAME
            try{SetupPanel();}catch(Exception e){DebugLog("白名单面板初始化失败，可编辑配置文件 "+ConfigPath+" "+e);}
#endif
        }
        catch(Exception e){Detach();DebugLog("更好用的自动拾取 加载失败 "+e);}
    }
    internal static void Attach(string config)
    {
        frame=-1;ConfigPath=config;rv=null;Editing=false;scanAfter=0;
        EnsureConfig(config);
        game=new Game();
        collector=new Collector(game,config);
        hooks=new Harmony(Id);
        hooks.Patch(R.Fn(game.Controller,"Update"),postfix:new HarmonyMethod(
            typeof(Plugin).GetMethod(nameof(AfterUpdate),BindingFlags.Static|BindingFlags.NonPublic)));
        Info("更好用的自动拾取 1.0.1 已加载。"+collector.Key+" 开关，Shift+"+collector.Key+" 白名单，Ctrl+"+collector.Key+" 重读。");
    }
#if GAME
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    void SetupPanel(){AddComponent<PickupPanel>();PickupPanel.Setup(hooks);}
#endif
    public override bool Unload(){Detach();return true;}
    internal static void Detach(){collector=null;hooks?.UnpatchSelf();hooks=null;game=null;rv=null;Editing=false;}
    static void AfterUpdate()
    {
        if(collector==null||updating||Editing)return;
        try
        {
            updating=true;
            int n=game.Frame;
            if(frame==n)return;
            frame=n;
            collector.Update();
        }
        catch(Exception e)
        {
            DebugLog(e.ToString());
            R.Try(()=>game.Say("接口异常，已停止拾取。请查 BepInEx 日志"));
            collector=null; // Never retry an ambiguous transfer.
        }
        finally{updating=false;}
    }
}
