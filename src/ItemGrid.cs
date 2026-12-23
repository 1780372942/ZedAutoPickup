#if GAME
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace ZedAutoPickup;

internal static partial class Desk
{
    static readonly ItemBook book=new();
    static readonly Type itemManager=R.Find("ItemManager","Assembly-CSharp");
    static int itemPage;
    static bool advanced,onlySelected;
    static string itemGroup,query="";
    internal static void ItemPage(string group)
    {
        itemGroup=group;advanced=false;onlySelected=false;query="";itemPage=0;
    }
    static void RefreshItems(bool force)
    {
        if(Plugin.ConfigPath==null)return;
        book.Refresh(itemManager,Path.GetDirectoryName(Plugin.ConfigPath),Time.realtimeSinceStartup,force);
    }
    static void Mark(float x,float y,bool full,bool mixed=false)
    {
        int color=full?Mint:mixed?Gold:Muted;
        Fill(x,y,20,20,color);
        if(!full&&!mixed)Fill(x+1.5f,y+1.5f,17,17,Panel);
        if(mixed)Fill(x+4,y+9,12,2,Ink);
        if(!full)return;
        for(int i=0;i<5;i++)Fill(x+3+i,y+9+i,2.5f,2.5f,Ink);
        for(int i=0;i<9;i++)Fill(x+7+i,y+13-i,2.5f,2.5f,Ink);
    }
    static readonly int[] groupArt={0,29,54,63,80,1801,200,220,400,100,500,900,910,1900,1100,99};
    static readonly Dictionary<string,(string text,int size)> titles=new();
    static float titleScale;
    static string FitTitle(string name,out int size)
    {
        if(titleScale!=scale){titles.Clear();titleScale=scale;}
        if(titles.TryGetValue(name,out var entry)){size=entry.size;return entry.text;}
        var label=new GUIContent(name);
        style.fontStyle=FontStyle.Bold;
        bool Fits(string value,int points)
        {
            style.fontSize=Math.Max(10,Mathf.RoundToInt(points*scale));
            label.text=value;
            return style.CalcSize(label).x<=Mathf.Floor(108*scale);
        }
        string shown=name;
        size=15;
        while(size>13 && !Fits(shown,size))size--;
        if(!Fits(shown,size))
        {
            int lo=0,hi=name.Length;
            while(hi>lo+1)
            {
                int mid=(lo+hi)/2;
                if(Fits(name.Substring(0,mid)+"…",size))lo=mid;
                else hi=mid;
            }
            if(lo>0 && char.IsHighSurrogate(name[lo-1]))lo--;
            shown=name.Substring(0,lo).TrimEnd()+"…";
        }
        titles[name]=(shown,size);
        return shown;
    }
    static void GroupGrid()
    {
        if(Btn(224,124,132,34,"搜索全部物品",Deep,Mint))ItemPage("");
        if(Btn(364,124,104,34,"仅看已选")){ItemPage("");onlySelected=true;}
        Text(486,124,345,34,"点方框全选或清空，点分类名挑选单品",15,Muted);
        if(Btn(852,124,110,34,"单品例外",Row,Muted))advanced=true;
        int total=0;
        for(int i=0;i<Categories.Names.Length;i++)
        {
            var name=Categories.Names[i];
            var list=book.ByGroup[name];
            int n=list.Count(b=>rules.IsChecked(who,b));
            total+=n;
            bool full=list.Length>0?n==list.Length:rules.Selected[who].Contains(name);
            bool mixed=!full&&n!=0;
            int x=224+i%4*186,y=170+i/4*77;
            bool hot=Over(x,y,180,68);
            Fill(x,y,180,68,hot?Hover:full?Deep:Row);
            Mark(x+10,y+24,full,mixed);
            Fill(x+39,y+13,1,42,Border);
            if(Event.current.type==EventType.Repaint)
                PictureAt(Array.Find(list,b=>b.Id==groupArt[i])??list.FirstOrDefault(),x+46,y+12,44,44);
            Text(x+98,y+7,73,30,name,17,full?Mint:White,true);
            string count=book.Ready?$"{n} / {list.Length}":full?"已全选":"待载入";
            Text(x+98,y+34,80,26,count,13,mixed?Gold:full?Mint:Muted);
            Text(x+155,y+3,22,56,"›",22,hot?White:Muted,true,1);
            if(hot)hint=Over(x,y,40,68)?(full?"清空":"全选")+"「"+name+"」的全部物品，其他分类不变":"进入「"+name+"」逐件勾选，如"+examples[i];
            if(Hit(x,y,40,68)){rules.SetGroup(who,book,name,!full);dirty=true;}
            else if(Hit(x+40,y,140,68))ItemPage(name);
        }
        var others=book.ByGroup[ItemBook.Unknown];
        total+=others.Count(b=>rules.IsChecked(who,b));
        if(book.Ready)
            Text(224,484,389,45,(who==0?"人物":"房车")+"已选  "+total+" / "+book.All.Length+"  种物品",17,Mint,true);
        else Text(224,484,536,45,"物品目录载入中，可先按分类设置",16,Gold);
        if(others.Length!=0 && Btn(657,490,164,34,"未分类  "+others.Length,Row,Gold))ItemPage(ItemBook.Unknown);
        if(Btn(832,490,130,34,"刷新物品",Row,Muted))
        {pictures.Clear();titles.Clear();RefreshItems(true);Feedback(book.Ready?"已读取 "+book.All.Length+" 种物品":"尚未读取物品，请稍后重试");}
        if(Btn(224,553,112,40,"仅选材料"))
            Confirm("将当前清单改为仅拾取材料，清除其他选择？",()=>{
                rules.Reset(who,false);rules.SetGroup(who,book,"材料",true);dirty=true;});
        if(Btn(344,553,121,40,"清空本清单",Row,Red))
            Confirm("清空"+(who==0?"人物":"房车")+"的所有选择和例外？",()=>{rules.Reset(who,false);dirty=true;});
        if(hasRV && Btn(474,553,180,40,"复制人物清单到房车"))
            Confirm("用人物清单和搜尸设置替换房车设置？保留原半径。",()=>{rules.Duplicate();dirty=true;});
    }
    static void ItemGrid()
    {
        const int per=24;
        if(Btn(224,124,101,36,"‹ 返回分类")){ItemPage(null);return;}
        bool all=itemGroup=="";
        var list=all?book.All:book.ByGroup[itemGroup];
        int have=list.Count(b=>rules.IsChecked(who,b));
        Text(337,124,197,36,(all?"全部物品":itemGroup)+"   "+have+" / "+list.Length,16,White,true);
        Text(531,124,95,36,"名称 / ID",15,Muted);
        string next=Edit(613,124,199,36,query);
        if(next!=query){query=next;itemPage=0;}
        if(Btn(812,124,36,36,"×",Row,Muted,19)){query="";itemPage=0;}
        if(Btn(856,124,106,36,onlySelected?"已选  开":"仅看已选",onlySelected?Deep:Row,onlySelected?Mint:White))
        {onlySelected=!onlySelected;itemPage=0;}
        string needle=query.Trim();
        bool filtered=needle.Length!=0||onlySelected;
        var result=filtered?list.Where(item=>item.Matches(needle)&&(!onlySelected||rules.IsChecked(who,item)))
            .OrderByDescending(item=>item.Number==needle).ToArray():list;
        int pages=Math.Max(1,(result.Length+per-1)/per);
        var ev=Event.current;
        if(GUI.enabled && ev.type==EventType.ScrollWheel && Over(224,168,738,368))
        {itemPage+=Math.Sign(ev.delta.y);ev.Use();}
        itemPage=Math.Clamp(itemPage,0,pages-1);
        if(result.Length==0)
            Text(224,267,738,78,!book.Ready?"物品目录尚未载入，请返回分类刷新":onlySelected?"没有符合条件的已选物品":"没有匹配的物品",18,Muted,true,1);
        for(int i=0;i<per&&itemPage*per+i<result.Length;i++)
        {
            var item=result[itemPage*per+i];
            int x=224+i%6*124,y=169+i/6*80;
            bool check=rules.IsChecked(who,item),hot=Over(x,y,118,75);
            Fill(x,y,118,75,hot?Hover:check?Deep:Row);
            if(check||hot)Fill(x,y+73,118,2,check?Mint:Muted);
            if(!PictureAt(item,x+24,y+2,78,51))
                Text(x+24,y+5,92,41,"#"+item.Number,item.Number.Length>8?12:14,Muted,false,1);
            Mark(x+5,y+5,check);
            string name=FitTitle(item.Name,out int size);
            Text(x+3,y+51,112,21,name,size,check?Mint:White,true,1);
            if(hot)hint=item.Name+"   /   "+item.Group+"   /   #"+item.Number+(check?"     点击取消":"     点击勾选");
            if(Hit(x,y,118,75)){rules.SetItems(who,book,new[]{item},!check);dirty=true;}
        }
        Text(224,492,338,40,(filtered?"筛选结果  ":"共  ")+result.Length+" 种     滚轮翻页",15,Muted);
        if(Btn(655,494,100,36,"上一页",Row,itemPage==0?Muted:White))itemPage=Math.Max(0,itemPage-1);
        Text(755,494,106,36,(itemPage+1)+" / "+pages,16,White,true,1);
        if(Btn(862,494,100,36,"下一页",Row,itemPage==pages-1?Muted:White))itemPage=Math.Min(pages-1,itemPage+1);
        if(!all||filtered)
        {
            void Change(bool check)
            {
                if(result.Length==0){Feedback("没有可操作的物品");return;}
                if(filtered)rules.SetItems(who,book,result,check);else rules.SetGroup(who,book,itemGroup,check);
                dirty=true;
            }
            if(!onlySelected && Btn(224,553,128,40,filtered?"全选结果":"全选本类",Deep,Mint))Change(true);
            if(Btn(onlySelected?224:362,553,128,40,filtered?"取消勾选结果":"清空本类",Row,Red))
            {
                if(all && onlySelected && needle.Length==0 && result.Length>0)
                    Confirm("取消当前清单已勾选的 "+result.Length+" 种物品？",()=>Change(false));
                else Change(false);
            }
            Text(onlySelected?368:508,553,267,40,filtered?"作用于全部匹配结果":"作用于本类所有页",14,Muted);
        }
        else Text(224,553,540,40,"输入名称或 ID 查找物品，点物品即可勾选。",15,Muted);
    }
    static void ManualIds()
    {
        if(Btn(224,126,117,38,"‹ 返回分类"))
        {
            rules.ValidateIds();ItemPage(null);return;
        }
        Text(224,186,738,35,"额外允许的物品 ID",18,Mint,true);
        string allow=Edit(224,231,738,46,rules.Extra[who]);
        Text(224,300,738,35,"强制排除的物品 ID",18,Gold,true);
        string deny=Edit(224,345,738,46,rules.Deny[who]);
        if(allow!=rules.Extra[who]||deny!=rules.Deny[who])
        {rules.Extra[who]=allow;rules.Deny[who]=deny;dirty=true;}
        Text(224,417,735,36,"每项填写数字，用逗号分隔。排除优先于允许和分类全选。",16,Muted);
        Text(224,459,735,36,"逐件勾选时，面板会自动维护这里的例外，平时无需手填。",15,Muted);
    }
}
#endif
