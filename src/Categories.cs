using System;
using System.Collections;
using System.Collections.Generic;

namespace ZedAutoPickup;

internal static class Categories
{
    internal static readonly string[] Names =
    {
        "材料", "零件", "工具", "车配件", "能源", "种子", "食品", "医疗",
        "武器", "弹药", "装备", "防御", "家居", "宠物", "容器", "其他"
    };

    // Numeric ItemType fallback for interop wrappers which return an integer.
    // "Liqiud" is the game's spelling. ItemType values are NOT item IDs.
    static readonly string[] Types =
    {
        "Material", "Food", "FaceMask", "MeleeWeapon", "RangedWeapon", "Clothing",
        "Ammo", "Backpack", "Throwable", "Magazine", "Arrow", "GunPart", "Deployable",
        "Container", "Liqiud", "Cloak"
    };

    internal static string ItemType(object attr)
    {
        string type=R.Opt(attr,"itemType")?.ToString();
        return int.TryParse(type,out int index)&&(uint)index<Types.Length?Types[index]:type;
    }

    internal static string Classify(object attr, int id)
    {
        // ID 0 is wood. A hiddenItem flag also occurs on ordinary raw materials.
        if (attr == null || id < 0 || R.Opt(attr, "isMissingMod") is true) return null;
        var type=ItemType(attr);
        string guid=R.Opt(attr,"modGuid")?.ToString();
        bool native=string.IsNullOrEmpty(guid);
        if (id>80000)
        {
            string label=R.Opt(attr,"itemName")?.ToString()??"";
            if(id is 88101 or 88102 or 88103 or 88106 or 88111 &&
                (label.Contains("模组")||label.Contains("模組")||label.Contains("炮管")||label.Contains("砲管")))return "零件";
            if(id is 973500 or 973703 or 927618 or 284677 &&
                (label.Contains("调校器")||label.Contains("提取器")||label.Contains("召唤枪")||label.Contains("呼叫器")))return "工具";
            if(type=="Material" && (label.Contains("衬板")||label.Contains("防弹板")||
                label.Contains("甲壳再生板")||label.Contains("织物覆层")||label.Contains("吸能垫")||
                label.Contains("弹匣挂袋")||label.Contains("舒适内衬")))return "装备";
        }
        if(guid is "nanami.zedzone.bodytraining.grand_angler" or "nanami.zedzone.bodytraining.mountain_breaker")return "工具";
        if(native)
        {
            if(id is 520 or 521 or 42 or >=2000 and <=2003)return "零件";
            if(id is >=530 and <=532 or 1087)return "容器";
            if(id is 1063 or 1065)return "家居";
            if(id is 1066 or 1067)return "能源";
            if(id is 1074 or >=90 and <=93 or 95)return "工具";
            if(id==203 && type=="Food")return "医疗";
        }
        if(native && type is "Material" or "Deployable" or "Throwable" or "Liqiud" or "Liquid")
        {
            if(id is 934 or 2066)return "工具";
            if(id is 2030 or >=2032 and <=2039 or >=2042 and <=2046)return "车配件";
            if(id is 2031 or 2047)return "能源";
            if(id is 2050 or 2052 or 2053 or 2054)return "其他";
            if(id is >=2055 and <=2065)return "家居";
        }

        switch (type)
        {
            case "RangedWeapon": return "武器";
            case "MeleeWeapon":
                return native && id is 300 or >=302 and <=304 or >=306 and <=312 or 320 or 323 or 324 or 360 or 361 or 370 ? "工具" : "武器";
            case "Ammo": case "Magazine": case "Arrow": return "弹药";
            case "GunPart": return "零件";
            case "FaceMask": case "Clothing": case "Backpack": case "Cloak": return "装备";
            case "Container": return "容器";
            case "Throwable":
                if (native && id == 1907) return "宠物";
                if (native && id == 620) return "医疗";
                return "武器";
            case "Food": case "Material": case "Deployable": case "Liqiud": case "Liquid": break;
            default: return null;
        }

        // Use specific native exceptions only after checking both origin and broad type.
        // Reference: IndieDev-LevenLiu/zedzone mod-docs 12, xma1Soap/ZEDZONE_SaveEditor src/items.tsv.
        if (native)
        {
            string known = type switch
            {
                "Material" => id switch
                {
                    0 or 1 or 2 or 3 or 4 or 8 or 9 or 14 or 23 or 30 or 46 => "材料",
                    29 or 35 or 60 or 61 or 62 or 64 or 1060 or 1061 or 1062 or 1070 or
                        1078 or 1081 or 1082 or >= 1400 and <= 1499 => "零件",
                    21 or 33 or 50 or >= 52 and <= 58 or 69 or 78 or 79 or 1068 or 1075 => "工具",
                    63 or 65 or 77 or 85 => "车配件",
                    41 or >= 80 and <= 84 or 86 or 278 => "能源",
                    44 or >= 1801 and <= 1812 => "种子",
                    >= 70 and <= 74 or 1080 or 1086 or 1092 or 2024 => "武器",
                    1076 or 1077 or 1083 or 1084 or 1085 or >= 1601 and <= 1626 => "装备",
                    1064 => "家居",
                    1900 or 1901 or 1902 or 1910 or 1911 or 1920 => "宠物",
                    40 or 43 or 98 or 99 or 1090 or 1091 or >= 2010 and <= 2014 => "其他",
                    _ => null
                },
                "Food" => id switch
                {
                    242 => "种子",
                    1905 or 1906 => "宠物",
                    >= 220 and <= 224 or 234 or >= 249 and <= 252 or >= 270 and <= 277 or
                        >= 1930 and <= 1933 or 1940 => "医疗",
                    _ => null
                },
                "Liqiud" or "Liquid" => id switch
                {
                    1200 or 1201 or 1204 => "食品",
                    1202 or 1203 => "能源",
                    1205 or 1206 => "材料",
                    _ => null
                },
                "Deployable" => id switch
                {
                    >= 900 and <= 906 or >= 960 and <= 963 => "防御",
                    910 or 911 or 950 => "家居",
                    930 or 931 or 932 => "工具",
                    >= 940 and <= 942 or >= 945 and <= 947 => "其他",
                    _ => null
                },
                _ => null
            };
            if (known != null) return known;
        }

        // GetItemFeatureByFeatureType can return a global default for an absent feature.
        // Only trust the features actually registered on this item.
        var features = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        ReadFeatures(R.Opt(attr, "itemFeatures"), features);
        ReadFeatures(R.Opt(R.Opt(attr, "itemFeatureDataDic"), "Keys"), features);
        bool Has(string tag) => features.Contains(tag);
        if (Has("PetFood") || Has("PetCollar") || Has("PetPouch") || Has("PetVest")) return "宠物";
        if (Has("Crop")) return "种子";
        if (Has("VehicleBattery") || Has("VehicleTire") || Has("VehicleHeadLight")) return "车配件";
        if (Has("Battery") || Has("PortableCharger") || Has("SolarCharger")) return "能源";
        if (Has("HeadDecoration") || Has("ExoskeletonEquipment") || Has("SpecialEquipment")) return "装备";
        if (Has("AccessCard")) return "其他";

        string name = (R.Opt(attr, "itemName") ?? R.Opt(attr, "ItemName") ??
                       R.Opt(attr, "ItemName_EN"))?.ToString() ?? "";
        bool Named(string word) => name.Contains(word, StringComparison.OrdinalIgnoreCase);
        if (type == "Food")
        {
            // Bandage also appears on textile materials. FishBait can mean raw meat or fish.
            if (Has("Bandage") || R.Opt(attr, "stopBleeding") is true ||
                R.Opt(attr, "healAllInjuries") is true || Named("药剂") || Named("药片") ||
                Named("急救") || Named("绷带") || Named("血清") || Named("medkit") ||
                Named("bandage") || Named("antibiotic")) return "医疗";
            return "食品";
        }
        if (type == "Liqiud" || type == "Liquid")
        {
            if (Named("燃油") || Named("柴油") || Named("汽油") || Named("fuel") || Named("diesel")) return "能源";
            if (Named("饮用水") || Named("净水") || Named("water")) return "食品";
            return null;
        }
        if (type == "Deployable")
        {
            if (Named("陷阱") || Named("地雷") || Named("炮塔") || Named("防御") ||
                Named("turret") || Named("trap")) return "防御";
            if (Named("家具") || Named("睡袋") || Named("台灯") || Named("sleeping bag")) return "家居";
            return null;
        }

        if (Has("Fertilizer") || Named("种子") || Named("菌种") || Named("seed")) return "种子";
        if (Has("PortableStove") || Has("PortableFridge")) return "家居";
        if (Has("LightingTool") || Has("PickLock") || Has("TirePump") || Has("SprayPaint") ||
            Has("SlaughterTool") || Has("Decoder") || Has("Talkie") || Has("FishBait") ||
            Has("HandheldDevice") || Has("Ignite") || Has("BreakDoor")) return "工具";
        if (Has("MeleeWeaponAttachment") || Named("零件") || Named("元件") || Named("组件") ||
            Named("传感器") || Named("parts") || Named("component")) return "零件";
        if (Named("维修工具") || Named("修理包") || Named("repair kit")) return "工具";
        return "材料";
    }

    static void ReadFeatures(object list, HashSet<string> result)
    {
        if (list == null) return;
        if (list is IEnumerable managed)
        {
            foreach (var value in managed) if (value != null) result.Add(value.ToString());
            return;
        }
        // Generated IL2CPP lists and dictionary keys may expose only a native enumerator.
        if (R.Methods(list.GetType(), "GetEnumerator", 0).Length == 0) return;
        var it = R.Call(list, "GetEnumerator");
        if (it == null) return;
        try
        {
            while (R.Call(it, "MoveNext") is true)
                if (R.Opt(it, "Current") is object value) result.Add(value.ToString());
        }
        finally
        {
            if (R.Methods(it.GetType(), "Dispose", 0).Length != 0) R.Call(it, "Dispose");
        }
    }
}
