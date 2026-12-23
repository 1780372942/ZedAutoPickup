using System;

namespace ZedAutoPickup;

internal sealed class Collector
{
    readonly Game g;
    readonly string file;
    Settings cfg;
    readonly Scanner scanner;
    readonly Corpses corpses;
    internal bool Enabled=>enabled;
    internal bool ToggleRequested;
    internal bool Reload()=>Load(true);
    readonly Type seatsType=R.Find("ZedZone.Net.NetVehicleSync","Assembly-CSharp");
    string warning,mode;
    Cabin cabin;
    bool enabled,online,wasAboard;
    object player;
    float next,transitionEnd;
    internal string Key => cfg?.Key??"F4";
    internal Collector(Game game,string fileName)
    {
        g=game;file=fileName;
        scanner=new Scanner(g);
        corpses=new Corpses(g);
        Load(false);
    }
    bool Load(bool notify)
    {
        try{cfg=new Settings(file,g.Keys);warning=null;mode=null;next=0;}
        catch(Exception e)
        {
            enabled=false;
            warning="白名单读取失败，已关闭拾取。"+e.GetBaseException().Message;
            if(notify)g.Say(warning);else Plugin.DebugLog(warning);
            return false;
        }
        if(notify)g.Say("已重读白名单，拾取"+(enabled?"开启":"关闭"));
        return true;
    }
    void Status(string s)
    {
        if(mode==s)return;
        mode=s;
        g.Say(s);
    }
    void NewSession(object p)
    {
        player=p;online=g.Online;enabled=false;
        wasAboard=false;next=transitionEnd=0;mode=null;scanner.Reset();
        corpses.Reset();
        cabin=Plugin.ResolveCabin();
    }
    object PassengerSeat()
    {
        if(!g.Online || seatsType==null)return null;
        var sync=R.Opt(seatsType,"instance");
        var ids=R.Opt(sync,"m_idByData");
        var live=R.Opt(g.Vehicle,"s_liveVehicles");
        if(ids==null||live==null||R.Opt(g.Net,"instance")==null)return null;
        int pid=Convert.ToInt32(R.Get(R.Get(g.Net,"instance"),"localPlayerId"));
        int n=Game.Count(live);
        for(int i=0;i<n;i++)
        {
            var car=Game.At(live,i);
            var data=R.Opt(car,"vehicleData");
            if(data==null)continue;
            object[] args={data,0};
            if(R.Call(ids,"TryGetValue",args) is not true)continue;
            var seats=R.Call(sync,"GetSeats",args[1]);
            var list=R.Opt(seats,"passengers");
            if(list==null)continue;
            for(int j=0;j<Game.Count(list);j++)
                if(Convert.ToInt32(Game.At(list,j))==pid)return car;
        }
        return null;
    }
    internal void Update()
    {
        bool fromPanel=ToggleRequested;ToggleRequested=false;
        bool pressed=fromPanel || g.InputKey(Key,true);
        if(!fromPanel && pressed)
        {
            if(g.Typing || g.InputKey("LeftShift") || g.InputKey("RightShift") ||
               g.InputKey("LeftAlt") || g.InputKey("RightAlt"))return;
            if(g.InputKey("LeftControl")||g.InputKey("RightControl")){Load(true);return;}
        }
        var p=g.Player;
        if(p==null || R.Opt(g.GC,"initFinishFlag") is false)
        {
            if(player!=null){player=null;enabled=false;cabin=null;}
            return;
        }
        if(!enabled && !pressed)return;
        if(!R.Same(player,p) || online!=g.Online)NewSession(p);
        if(pressed)
        {
            if(!g.CanCollect){enabled=false;g.Say("联机时只允许房主开启自动拾取");return;}
            if(enabled){enabled=false;g.Say("自动拾取已关闭");return;}
            if(!Load(false)){g.Say(warning);return;}
            if(!g.Alive(p)){g.Say("角色当前不能拾取");return;}
            enabled=true;wasAboard=false;transitionEnd=0;mode=null;next=0;
        }
        if(!enabled)return;
        if(!g.CanCollect || !g.Alive(p))
        {enabled=false;g.Say("已关闭自动拾取，请在恢复后重新开启");return;}
        if(g.Paused || R.Opt(p,"isSleeping") is true || R.Opt(p,"characterData")==null)return;
        cabin??=Plugin.ResolveCabin();
        if(cabin?.Transition==true){wasAboard=true;return;}
        if(g.Now<next && next-g.Now<1f)return;
        next=g.Now+0.25f;
        var car=R.Get(p,"drivingVehicle")??PassengerSeat();
        bool inside=cabin?.Inside==true;
        bool seated=car!=null || R.Flag(p,"isDriving") || R.Opt(p,"isPassenger") is true;
        if(seated || inside)
        {
            wasAboard=true;
            if(cabin==null){Status("乘车时已暂停人物拾取");return;}
            if(inside)
            {
                var current=cabin.Current;
                if(current==null || (car!=null && !R.Same(car,current)))
                {Status("等待确认生活舱所属房车");return;}
                car=current;
            }
            if(!g.Loaded(car)||!cabin.Recognises(car))
            {
                Status("未确认当前车辆为末日房车，暂停拾取");
                return;
            }
            var trunk=R.Opt(R.Get(car,"vehicleData"),"inventoryData");
            if(trunk==null || R.Opt(trunk,"isLocked") is not false)
            {Status("车尾储物不可用，已暂停拾取");return;}
            if(cabin.Busy(trunk) || g.Online &&
                ((g.Containers!=null && R.Call(g.Containers,"HostIsVehicleStorageBusy",car,0) is true) ||
                 (g.Shared!=null && R.Call(g.Shared,"HostHasRemoteViewersOfInventory",trunk) is true)))
            {Status("储物正在使用，等待关闭后再拾取");return;}
            if(cfg.RV.Empty){Status("房车白名单为空，乘车时不拾取");return;}
            Status("房车拾取已开启，物品直接放入车尾储物");
            scanner.Scan(car,trunk,cfg.RV,inside && !g.Online);
            if(cfg.RV.Corpses)corpses.Scan(car,trunk,cfg.RV);
            return; // Never fall through to personal inventory on board.
        }
        if(wasAboard)
        {
            wasAboard=false;transitionEnd=g.Now+0.8f;
            return;
        }
        if(g.Now<transitionEnd)return;
        if(cfg.Foot.Empty){Status("步行白名单为空，步行时不拾取");return;}
        Status("步行拾取已开启，物品由角色收取");
        scanner.Scan(p,null,cfg.Foot);
        if(cfg.Foot.Corpses)corpses.Scan(p,null,cfg.Foot);
    }
}
