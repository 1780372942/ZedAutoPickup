using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;

namespace ZedAutoPickup;

internal sealed class PanelRules
{
    readonly string path,original;
    readonly Type key;
    internal readonly HashSet<string>[] Selected=new HashSet<string>[2];
    internal readonly float[] Radius=new float[2];
    internal readonly bool[] Bodies=new bool[2];
    internal readonly string[] Extra=new string[2],Deny=new string[2];
    internal string Shortcut;
    readonly string[] lastExtra=new string[2],lastDeny=new string[2];
    readonly HashSet<int>[] allow={new(),new()},deny={new(),new()};
    static HashSet<int> Parse(string text)
    {
        var set=new HashSet<int>();
        foreach(string part in text.Split(new[]{',','，','、'},StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries))
        {
            if(!int.TryParse(part,NumberStyles.None,CultureInfo.InvariantCulture,out var id))
                throw new FormatException("请先检查 ID 输入，只填数字和逗号");
            set.Add(id);
        }
        return set;
    }
    void Prepare(int i)
    {
        if(Extra[i]==lastExtra[i]&&Deny[i]==lastDeny[i])return;
        var a=Parse(Extra[i]);var d=Parse(Deny[i]);
        allow[i]=a;deny[i]=d;lastExtra[i]=Extra[i];lastDeny[i]=Deny[i];
    }
    internal void ValidateIds(){Prepare(0);Prepare(1);}
    void Flush(int i)
    {
        lastExtra[i]=Extra[i]=string.Join(",",allow[i].OrderBy(x=>x));
        lastDeny[i]=Deny[i]=string.Join(",",deny[i].OrderBy(x=>x));
    }
    internal bool IsChecked(int i,PickItem item)
    {
        Prepare(i);
        return !deny[i].Contains(item.Id)&&(Selected[i].Contains(item.Group)||allow[i].Contains(item.Id));
    }
    internal void SetItems(int i,ItemBook book,IEnumerable<PickItem> items,bool check)
    {
        Prepare(i);
        var touched=new HashSet<string>();
        foreach(var item in items.ToArray())
        {
            touched.Add(item.Group);
            allow[i].Remove(item.Id);deny[i].Remove(item.Id);
            if(Selected[i].Contains(item.Group))
            {
                if(!check)deny[i].Add(item.Id);
            }
            else if(check)allow[i].Add(item.Id);
        }
        if(!check)foreach(string group in touched)
        {
            if(!Selected[i].Contains(group))continue;
            var current=book.ByGroup[group];
            if(current.Length==0||current.Any(item=>!deny[i].Contains(item.Id)))continue;
            Selected[i].Remove(group);
            foreach(var item in current){deny[i].Remove(item.Id);allow[i].Remove(item.Id);}
        }
        Flush(i);
    }
    internal void SetGroup(int i,ItemBook book,string group,bool check)
    {
        Prepare(i);
        if(!book.ByGroup.TryGetValue(group,out var current))throw new ArgumentException("未知分类");
        if(check && group!=ItemBook.Unknown)Selected[i].Add(group);else Selected[i].Remove(group);
        foreach(var item in current)
        {
            allow[i].Remove(item.Id);deny[i].Remove(item.Id);
            if(check && group==ItemBook.Unknown)allow[i].Add(item.Id);
        }
        Flush(i);
    }
    internal PanelRules(string file,Type keys)
    {
        path=file;key=keys;
        original=File.ReadAllText(file);
        var config=new Settings(path,keys);
        Shortcut=config.Key;
        for(int i=0;i<2;i++)
        {
            var rules=i==0?config.Foot:config.RV;
            Selected[i]=new(rules.Groups);
            Radius[i]=rules.Radius;
            Bodies[i]=rules.Corpses;
            Extra[i]=string.Join(",",rules.Allow.OrderBy(x=>x));
            Deny[i]=string.Join(",",rules.Deny.OrderBy(x=>x));
        }
    }
    internal void Duplicate()
    {
        Selected[1]=new(Selected[0]);Extra[1]=Extra[0];Deny[1]=Deny[0];Bodies[1]=Bodies[0];
    }
    internal void Reset(int i,bool materials)
    {
        Selected[i].Clear();Extra[i]="";
        if(materials)Selected[i].Add("材料");else Deny[i]="";
    }
    internal void Save()
    {
        var rows=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){{"Key",Shortcut}};
        for(int i=0;i<2;i++)
        {
            string prefix=i==0?"Foot":"RV";
            rows[prefix]=string.Join(",",Categories.Names.Where(Selected[i].Contains));
            rows[prefix+"Corpses"]=Bodies[i]?"true":"false";
            rows[prefix+"Allow"]=Extra[i].Trim();rows[prefix+"Deny"]=Deny[i].Trim();
            rows[prefix+"Radius"]=Radius[i].ToString("0.##",CultureInfo.InvariantCulture);
        }
        var output=new List<string>();
        foreach(var line in original.Replace("\r","").TrimEnd('\n').Split('\n'))
        {
            var words=line.Split('=',2);
            string field=words[0].Trim();
            if(!field.StartsWith('#') && rows.Remove(field,out var value))output.Add(field+"="+value);
            else output.Add(line);
        }
        foreach(var pair in rows)output.Add(pair.Key+"="+pair.Value);
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            File.WriteAllLines(temp,output,new UTF8Encoding(false));
            _=new Settings(temp,key);
            if(File.ReadAllText(path)!=original)throw new IOException("白名单已在别处改动，请关闭后重开");
            File.Move(temp,path,true);
        }
        finally{if(File.Exists(temp))File.Delete(temp);}
    }
}
