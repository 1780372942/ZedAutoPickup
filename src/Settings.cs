using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace ZedAutoPickup;

internal sealed class Profile
{
    internal readonly HashSet<string> Groups;
    readonly HashSet<int> allow, deny;
    internal IEnumerable<int> Allow=>allow;
    internal IEnumerable<int> Deny=>deny;
    internal readonly float Radius;
    internal readonly bool Corpses;
    internal bool Empty => Groups.Count==0 && allow.Count==0;
    internal Profile(Dictionary<string,string> rows,string key, int limit)
    {
        string[] Values(string field) => rows[field].Split(new[]{',','，','、'},StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries);
        HashSet<int> Ids(string field)
        {
            HashSet<int> set=new();
            foreach(string value in Values(field))
            {
                if(!int.TryParse(value,NumberStyles.None,CultureInfo.InvariantCulture,out var id))
                    throw new FormatException(field+" 中的物品 ID 无效 "+value);
                set.Add(id);
            }
            return set;
        }
        Groups=new(Values(key),StringComparer.Ordinal);
        Corpses=!rows.TryGetValue(key+"Corpses",out var scan) || bool.Parse(scan);
        foreach(string group in Groups)
            if(!Categories.Names.Contains(group)) throw new FormatException("无法识别的分类 "+group);
        allow=Ids(key+"Allow");
        deny=Ids(key+"Deny");
        Radius=float.Parse(rows[key+"Radius"],NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture);
        if(!float.IsFinite(Radius)||Radius<1||Radius>limit) throw new FormatException(key+" 半径须在 1 到 "+limit+" 之间");
    }
    internal bool Match(int id,object attr) => id>=0 && attr!=null && !deny.Contains(id)
        && R.Opt(attr,"isMissingMod") is not true
        && (allow.Contains(id) || Groups.Contains(Categories.Classify(attr,id)));
}
internal sealed class Settings
{
    internal readonly Profile Foot, RV;
    internal readonly string Key;
    internal Settings(string file,Type keyType)
    {
        var rows=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach(string raw in File.ReadAllLines(file,new UTF8Encoding(false,true)))
        {
            string l=raw.Trim();
            if(l.Length==0||l.StartsWith('#'))continue;
            int eq=l.IndexOf('=');
            if(eq<=0 || !rows.TryAdd(l[..eq].Trim(),l[(eq+1)..].Trim()))
                throw new FormatException("格式错误或重复设置 "+l);
        }
        // A person-only INI is valid. A partial RV block still fails validation
        // so a typo cannot silently change a user's vehicle rules.
        if(!rows.Keys.Any(k=>k.StartsWith("RV",StringComparison.OrdinalIgnoreCase)))
        {
            rows.Add("RV","材料");rows.Add("RVRadius","6");rows.Add("RVAllow","");rows.Add("RVDeny","");
        }
        foreach(string key in new[]{"Foot","RV","FootRadius","RVRadius","FootAllow","RVAllow","FootDeny","RVDeny","Key"})
            if(!rows.ContainsKey(key))throw new FormatException("缺少设置 "+key);
        if(rows.Count!=9+(rows.ContainsKey("FootCorpses")?1:0)+(rows.ContainsKey("RVCorpses")?1:0))
            throw new FormatException("请检查 Pickup.ini 的键名");
        Foot=new(rows,"Foot",5);
        RV=new(rows,"RV",12);
        Key=rows["Key"];
        if(!Enum.TryParse(keyType,Key,true,out object keycode) || !Enum.IsDefined(keyType,keycode)
            || !string.Equals(keycode.ToString(),Key,StringComparison.OrdinalIgnoreCase) || keycode.ToString()=="None")
            throw new FormatException("无效按键 "+Key);
    }
}
