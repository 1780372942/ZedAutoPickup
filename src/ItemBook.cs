using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Linq;
using System.Text.RegularExpressions;

namespace ZedAutoPickup;

internal sealed record PickItem(int Id,string Group,string Name)
{
    internal string Number=Id.ToString(CultureInfo.InvariantCulture);
    internal string ArtPath {get;init;}
    internal bool Matches(string text)=>text.Length==0||Number.Contains(text)||
        Name.Contains(text,StringComparison.OrdinalIgnoreCase);
}
internal sealed class ItemBook
{
    internal const string Unknown="未分类";
    internal static readonly string[] Groups=Categories.Names.Append(Unknown).ToArray();
    internal PickItem[] All=Array.Empty<PickItem>();
    internal Dictionary<string,PickItem[]> ByGroup=Groups.ToDictionary(g=>g,g=>Array.Empty<PickItem>());
    internal int Version;
    internal object Manager;
    internal bool Ready=>All.Length>0;
    int registry=-1,nlist=-1,ndict=-1;
    float next;
    bool warned;
    static readonly Regex Tags=new(@"</?(?:color|b|i|u|size|sprite|mark|font|alpha|voffset)(?:=[^<>]+)?>",RegexOptions.IgnoreCase);
    static string Clean(object field)=>Tags.Replace(field?.ToString()??"","").Replace('\t',' ').Replace('\r',' ').Replace('\n',' ').Trim();
    internal static string IconPath(string type,int id)
    {
        if(id<0)return null;
        string n=id.ToString(CultureInfo.InvariantCulture);
        if(type=="FaceMask")return "sprites/character/humanfacemask/"+n;
        if(type=="Clothing")return "sprites/character/human/human"+n;
        string dir=type switch
        {
            "Material" or "Food" or "MeleeWeapon" or "RangedWeapon" or "Ammo" or "Backpack"
                or "Throwable" or "Magazine" or "Arrow" or "GunPart" or "Deployable" or "Container"
                or "Cloak"=>type.ToLowerInvariant(),
            "Liqiud" or "Liquid"=>"liquid",
            _=>null
        };
        return dir==null?null:"sprites/items/"+dir+"/"+n;
    }
    static string ReadName(object attr,int id)
    {
        string other="";
        foreach(string field in new[]{"ItemName","itemName_Runtime","itemName","modLocaleName","ItemName_EN"})
        {
            string name;
            try{name=Clean(R.Opt(attr,field));}catch{continue;}
            if(name.Length==0 || name=="null" || name.StartsWith("MissingMod",StringComparison.OrdinalIgnoreCase))continue;
            if(name.Any(c=>c>='\u3400'&&c<='\u9fff'))return name;
            if(other.Length==0)other=name;
        }
        return other.Length!=0?other:"物品 #"+id;
    }
    static IEnumerable<object> Values(object dictionary)
    {
        if(dictionary is System.Collections.IDictionary managed)
        {
            foreach(var value in managed.Values)yield return value;
            yield break;
        }
        var collection=R.Get(dictionary,"Values");
        var it=R.Call(collection,"GetEnumerator");
        try{while(R.Call(it,"MoveNext") is true)yield return R.Get(it,"Current");}
        finally{if(Game.Exists(it.GetType(),"Dispose",0))R.Call(it,"Dispose");}
    }
    internal void Refresh(Type manager,string folder,float now,bool force=false)
    {
        if(!force && now<next)return;
        next=now+3f;
        try
        {
            var current=R.Opt(manager,"instance");
            if(current==null)return;
            int generation=Convert.ToInt32(R.Opt(manager,"registryVersion")??0);
            var list=R.Opt(current,"itemList");
            var dict=R.Opt(current,"itemAttrDic");
            int count=list==null?0:Game.Count(list), size=dict==null?0:Game.Count(dict);
            if(count+size==0)return;
            if(!force && Ready && R.Same(current,Manager)&&generation==registry&&count==nlist&&size==ndict)return;
            var attrs=new Dictionary<int,object>();
            void Accept(object a)
            {
                if(a==null)return;
                int id=Convert.ToInt32(R.Get(a,"itemId"));
                if(id<0)return;
                if(R.Opt(a,"isMissingMod") is true){attrs.Remove(id);return;}
                attrs[id]=a;
            }
            for(int i=0;i<count;i++)Accept(Game.At(list,i));
            if(size>0)
            {
                try{foreach(var value in Values(dict))Accept(value);}
                catch(Exception e)
                {
                    Plugin.DebugLog("物品注册表枚举失败，改用列表 "+e.GetBaseException().Message);
                    if(count==0)return;
                }
            }
            var items=new List<PickItem>(attrs.Count);
            int skipped=0;
            foreach(var pair in attrs)
            {
                try
                {
                    var group=Categories.Classify(pair.Value,pair.Key)??Unknown;
                    var guid=R.Opt(pair.Value,"modGuid")?.ToString();
                    var path=string.IsNullOrEmpty(guid)&&pair.Key<20000
                        ?IconPath(Categories.ItemType(pair.Value),pair.Key):null;
                    items.Add(new PickItem(pair.Key,group,ReadName(pair.Value,pair.Key)){ArtPath=path});
                }
                catch(Exception e)
                {
                    if(skipped++==0)Plugin.DebugLog("物品分类异常 #"+pair.Key+" "+e.GetBaseException().Message);
                }
            }
            if(items.Count==0)return;
            var rows=items.OrderBy(x=>x.Id).ToArray();
            bool changed=!R.Same(current,Manager) || generation!=registry || !All.SequenceEqual(rows);
            Manager=current;registry=generation;nlist=count;ndict=size;
            if(!changed && File.Exists(Path.Combine(folder,"Items.tsv")))return;
            All=rows;
            ByGroup=Groups.ToDictionary(name=>name,name=>All.Where(b=>b.Group==name).ToArray());
            Version++;
            Plugin.Info($"物品目录 {All.Length} 项，列表 {count}，注册表 {size}，异常 {skipped}。"+
                string.Join(" ",ByGroup.Select(p=>p.Key+p.Value.Length)));
            Export(folder);
        }
        catch(Exception ex)
        {
            if(!warned)Plugin.DebugLog("读取物品目录失败 "+ex);
            warned=true;
        }
    }
    void Export(string folder)
    {
        if(string.IsNullOrEmpty(folder))return;
        string path=Path.Combine(folder,"Items.tsv");
        var text=new StringBuilder("# ID\t分类\t名称\n");
        foreach(var b in All)text.Append(b.Number).Append('\t').Append(b.Group).Append('\t').Append(b.Name).Append('\n');
        string content=text.ToString();
        if(File.Exists(path)&&File.ReadAllText(path)==content)return;
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            File.WriteAllText(temp,content,new UTF8Encoding(false));
            File.Move(temp,path,true);
        }
        finally{if(File.Exists(temp))File.Delete(temp);}
    }
}
