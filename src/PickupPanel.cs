#if GAME
using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ZedAutoPickup;
public sealed class PickupPanel : MonoBehaviour
{
    public PickupPanel(IntPtr ptr):base(ptr){}
    public void Update()=>Desk.Update();
    public void LateUpdate()=>Desk.HoldCursor();
    public void OnGUI()=>Desk.Render();
    public void OnDisable()=>Desk.Disable();
    internal static void Setup(Harmony h)
    {
        foreach(var t in new[]{("MouseController","IsMouseOverUI",nameof(OverUI)),
            ("CharacterInput","get_anyBlockingPanelOpen",nameof(OverUI)),
            ("CharacterInput","get_CanPressMouse",nameof(BlockClick)),
            ("CharacterInput","TryClosePanels",nameof(OverUI)),
            ("CharacterInput","TryOpenPlayerPanel",nameof(NoMovement)),
            ("CharacterInput","UpdateCharacterInput",nameof(NoMovement))})
        {
            try
            {
                var target=R.Fn(R.Need(t.Item1),t.Item2);
                h.Patch(target,prefix:new HarmonyMethod(typeof(Desk).GetMethod(t.Item3,
                    BindingFlags.NonPublic|BindingFlags.Static)));
            }
            catch(Exception e){Plugin.DebugLog("无法隔离输入 "+t.Item2+" "+e.GetBaseException().Message);}
        }
        Plugin.Info("更好用的自动拾取 面板已就绪");
    }
    const string OverUI="OverUI",BlockClick="BlockClick",NoMovement="NoMovement";
}
internal static partial class Desk
{
    static PanelRules rules;
    static int who,pressedFrame=-1,closedFrame=-1;
    static string status="",hint="",pending="",readError="";
    static bool dirty,shown,wasVisible,click,discarding,hasRV;
    static Action pendingAction;
    static CursorLockMode wasLocked;
    static float resume,until;
    static readonly Type mouse=R.Find("MouseController","Assembly-CSharp");
    static string Shortcut=>Plugin.collector?.Key??"F4";
    static bool Blocked=>shown || Time.unscaledTime<resume;
    internal static bool OverUI(ref bool __result){if(!Blocked)return true;__result=true;return false;}
    internal static bool BlockClick(ref bool __result){if(!Blocked)return true;__result=false;return false;}
    internal static bool NoMovement()=>!Blocked;
    internal static void HoldCursor()
    {
        if(!shown)return;
        Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
    }
    static void Feedback(string s){status=s;until=Time.unscaledTime+4;}
    static void LoadRules()
    {
        try{rules=new PanelRules(Plugin.ConfigPath,typeof(KeyCode));readError="";}
        catch(Exception ex){rules=null;readError=ex.GetBaseException().Message;Plugin.DebugLog(readError);}
    }
    internal static void Open()
    {
        if(shown || closedFrame==Time.frameCount)return;
        LoadRules();
        wasVisible=Cursor.visible;wasLocked=Cursor.lockState;
        zoom=PanelLayout.Read();
        hasRV=Plugin.RVAvailable;who=0;
        dirty=false;pendingAction=null;status="";until=0;pressedFrame=Time.frameCount;
        ItemPage(null);pictures.Clear();titles.Clear();
        shown=Plugin.Editing=true;
        HoldCursor();
        RefreshItems(true);
    }
    internal static void Close()
    {
        if(!shown)return;
        // A later GameController.Update in this frame must not process the same key.
        shown=false;closedFrame=Time.frameCount;resume=Time.unscaledTime+0.2f;
        pendingAction=null;rules=null;pictures.Clear();titles.Clear();
        Cursor.lockState=wasLocked;Cursor.visible=wasVisible;
        R.Try(()=>R.Call(mouse,"InvalidateCursorCache"));
    }
    internal static void Disable(){Close();Plugin.Editing=false;closedFrame=-1;}
    static void Confirm(string label,Action action,bool discard=false)
    {
        pending=label;pendingAction=action;discarding=discard;
    }
    static void TryClose()
    {
        if(pendingAction!=null){pendingAction=null;return;}
        if(dirty)Confirm("白名单已更改，关闭前要保存吗？",Close,true);
        else Close();
    }
    internal static void Update()
    {
        try
        {
            if(!shown && closedFrame>=0 && Time.frameCount!=closedFrame)
            {closedFrame=-1;Plugin.Editing=false;}
            bool shift=Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift);
            if(shift && Enum.TryParse<KeyCode>(Shortcut,true,out var key) && Input.GetKeyDown(key) &&
               !Input.GetKey(KeyCode.LeftAlt) && !Input.GetKey(KeyCode.RightAlt) && (shown || !Plugin.Typing) &&
               Time.frameCount!=pressedFrame && Time.frameCount!=closedFrame)
            {
                if(shown)TryClose();else Open();
                return;
            }
            if(!shown)return;
            if(Input.GetKeyDown(KeyCode.Escape))
            {
                if(pendingAction==null && (itemGroup!=null||advanced))
                {
                    if(advanced)
                    {
                        try{rules.ValidateIds();}catch(FormatException ex){Feedback(ex.Message);return;}
                    }
                    ItemPage(null);
                }
                else TryClose();
                return;
            }
            if(Time.realtimeSinceStartup>5)RefreshItems(false);
        }
        catch(Exception e){Plugin.DebugLog("面板更新 "+e);Close();}
    }
    static GUIStyle style,field;
    static Font face;
    static float scale,ox,oy;
    static int zoom=PanelLayout.Normal;
    static void SizeButtons()
    {
        Text(656,22,87,34,"界面缩放",14,Muted,false,2);
        int next=zoom;
        if(Btn(756,22,36,34,"−",Row,zoom<=PanelLayout.Small?Muted:White,19))next-=10;
        if(Btn(795,22,67,34,zoom+"%",Panel,Mint,14))next=PanelLayout.Normal;
        if(Btn(865,22,36,34,"+",Row,zoom>=PanelLayout.Large?Muted:White,18))next+=10;
        if(Over(756,22,145,34))hint="点击百分比恢复默认大小";
        next=Math.Clamp(next,PanelLayout.Small,PanelLayout.Large);
        if(next==zoom)return;
        zoom=next;
        try{PanelLayout.Store(zoom);}
        catch(Exception e){Plugin.DebugLog("无法保存界面缩放 "+e.Message);Feedback("缩放仅在本次打开时生效");}
    }
    static Vector2 cursor;
    const int Ink=0x11191F, Panel=0x19242C, Row=0x202E37, Hover=0x2C424B,
        Border=0x344751, White=0xEFF6F6, Muted=0xA6B9BC, Mint=0x77E3C0, Deep=0x183F3B, Gold=0xFFC783, Red=0xFF9580;
    static Color C(int hex,float a=1)=>new Color(((hex>>16)&255)/255f,((hex>>8)&255)/255f,(hex&255)/255f,a);
    static Rect Box(float x,float y,float w,float h)=>new Rect(ox+Mathf.Round(x*scale),oy+Mathf.Round(y*scale),
        Mathf.Round(w*scale),Mathf.Round(h*scale));
    static void Fill(float x,float y,float w,float h,int color,float alpha=1)
    {
        GUI.color=C(color,alpha);GUI.DrawTexture(Box(x,y,w,h),Texture2D.whiteTexture);GUI.color=Color.white;
    }
    static void Text(float x,float y,float w,float h,string value,int size=15,int color=White,bool bold=false,int align=0)
    {
        style.alignment=align==1?TextAnchor.MiddleCenter:align==2?TextAnchor.MiddleRight:TextAnchor.MiddleLeft;
        style.fontSize=Math.Max(10,Mathf.RoundToInt(size*scale));style.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
        style.normal.textColor=C(color);
        GUI.Label(Box(x,y,w,h),new GUIContent(value??""),style);
    }
    static bool Over(float x,float y,float w,float h)=>cursor.x>=x && cursor.x<x+w && cursor.y>=y && cursor.y<y+h;
    static bool Hit(float x,float y,float w,float h)
    {
        if(!click||!Over(x,y,w,h))return false;
        click=false;Event.current.Use();GUIUtility.keyboardControl=0;return true;
    }
    static bool Btn(float x,float y,float w,float h,string name,int bg=Row,int fg=White,int size=15)
    {
        var hot=Over(x,y,w,h);
        Fill(x,y,w,h,hot?(bg==Mint?0xA2F8D7:Hover):bg);
        Text(x,y,w,h,name,size,fg,true,1);
        return Hit(x,y,w,h);
    }
    static string Edit(int x,int y,int w,int h,string value)
    {
        field.fontSize=Mathf.RoundToInt(16*scale);
        Fill(x,y,w,h,Ink);
        return GUI.TextField(Box(x+4,y+2,w-8,h-4),value,field);
    }
    static Font ResolveFace()
    {
        Font candidate=null;
        bool Good(Font f)
        {
            if(f==null)return false;
            try{return f.HasCharacter('中') && f.HasCharacter('拾');}catch{return false;}
        }
        try{candidate=R.Opt(R.Opt(R.Find("GameController"),"instance"),"defaultFont") as Font;
            if(Good(candidate))return candidate;}catch{}
        try
        {
            foreach(var f in Resources.FindObjectsOfTypeAll<Font>())
                if(Good(f))return f;
        }catch(Exception e){Plugin.DebugLog("游戏字体 "+e.GetBaseException().Message);}
        foreach(var name in new[]{"Microsoft YaHei","SimHei","微软雅黑","SimSun","Microsoft YaHei UI"})
            try{var f=Font.CreateDynamicFontFromOSFont(name,22);if(Good(f))return f;}
            catch(Exception e){Plugin.DebugLog(name+" "+e.GetBaseException().Message);}
        return candidate;
    }
    static void Prepare()
    {
        if(style!=null && face!=null)return;
        face=ResolveFace();
        Plugin.Info("更好用的自动拾取 面板字体 "+(face==null?"无":face.name));
        style=new GUIStyle();style.clipping=TextClipping.Clip;style.wordWrap=false;
        field=new GUIStyle(GUI.skin.textField);
        if(face!=null){style.font=face;field.font=face;}else style.font=GUI.skin.font;
        field.alignment=TextAnchor.MiddleLeft;
    }
    internal static void Render()
    {
        if(!shown)return;
        int depth=GUI.depth;var saved=GUI.color;bool enabled=GUI.enabled;
        try
        {
            GUI.depth=-30000; GUI.color=Color.white;Prepare();
            scale=PanelLayout.Scale(Screen.width,Screen.height,zoom);
            ox=Mathf.Round((Screen.width-992*scale)/2);oy=Mathf.Round((Screen.height-660*scale)/2);
            var ev=Event.current;var mp=ev.mousePosition;
            cursor=new Vector2((mp.x-ox)/scale,(mp.y-oy)/scale);
            bool modal=pendingAction!=null;
            bool down=ev.type==EventType.MouseDown && ev.button==0 && Time.frameCount>pressedFrame;
            click=down&&!modal;hint="";
            if(Time.frameCount==pressedFrame && ev.type==EventType.KeyDown)ev.Use();
            GUI.color=C(0x040A10,0.54f);GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);GUI.color=Color.white;
            Fill(0,0,992,660,Ink);Fill(0,0,992,3,Mint);
            Fill(0,3,196,657,Panel);
            Sidebar();
            if(!shown)return;
            Text(224,18,248,45,"更好用的自动拾取",25,White,true);
            if(dirty)Text(480,21,140,38,"未保存",14,Gold,true);
            SizeButtons();
            if(Btn(921,22,43,34,"×",Row,White,23))TryClose();
            if(!shown)return;
            GUI.enabled=!modal;
            Whitelist();
            GUI.enabled=true;
            Fill(224,606,740,1,Border);
            string message=Time.unscaledTime<until?status:hint!=""?hint:dirty?"保存并应用后，新的白名单才会生效。":"勾选允许拾取的物品。单独排除的物品优先跳过。";
            Text(224,613,739,34,message,14,Time.unscaledTime<until||dirty?Gold:Muted);
            if(modal)
            {
                click=down;Fill(0,0,992,660,0x04080C,0.82f);
                Fill(223,216,546,214,Panel);Fill(223,216,546,3,Gold);
                Text(249,239,490,34,discarding?"保存更改":"确认更改",22,White,true);
                Text(249,285,490,36,pending,16);
                if(Btn(discarding?321:462,364,115,39,discarding?"继续编辑":"取消"))pendingAction=null;
                if(discarding && Btn(449,364,126,39,"放弃修改",Row,Red))
                {pendingAction=null;Close();}
                if(Btn(593,364,150,39,discarding?"保存并关闭":"确认",Mint,Ink))
                {
                    var act=pendingAction;pendingAction=null;
                    try{if(!discarding||SaveRules())act?.Invoke();}
                    catch(Exception ex){Feedback("未应用  "+ex.GetBaseException().Message);Plugin.DebugLog(ex.ToString());}
                }
            }
            if(ev.type==EventType.MouseDown || ev.type==EventType.MouseUp || ev.type==EventType.ScrollWheel)ev.Use();
        }
        catch(Exception e){Plugin.DebugLog("更好用的自动拾取 面板绘图异常 "+e);Close();}
        finally{GUI.color=saved;GUI.depth=depth;GUI.enabled=enabled;}
    }
}
#endif
