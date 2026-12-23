using System;
using ZedAutoPickup;

internal static partial class Scenarios
{
    static void PanelLayoutScenarios()
    {
        static bool Near(float a,float b)=>MathF.Abs(a-b)<0.0001f;
        Check(Near(PanelLayout.Scale(1920,1080,110),1.10f) &&
              Near(PanelLayout.Scale(3840,2160,110),2.20f),
            "默认 110% 在全高清和 4K 下随原版画布等比放大");
        Check(Near(PanelLayout.Scale(2560,1080,100),1f) &&
              Near(PanelLayout.Scale(1920,1440,100),1f),
            "超宽屏按高度、较窄屏按宽度适配");
        Check(Near(PanelLayout.Scale(1920,1080,20),0.80f) &&
              Near(PanelLayout.Scale(1920,1080,170),1.40f),
            "自定义面板比例限制在 80% 到 140%");
        Check(Near(PanelLayout.Scale(1366,768,110),0.935f),
            "较低分辨率先保留可读的基础尺寸再乘用户比例");
        float narrow=PanelLayout.Scale(800,900,140);
        float shortScreen=PanelLayout.Scale(1280,540,140);
        Check(narrow>0 && narrow*992f<=772.01f && shortScreen>0 && shortScreen*660f<=512.01f,
            "小窗口宽高上限优先于最低缩放和用户放大，保留两侧边距");

        Check(ItemBook.IconPath("Material",0)=="sprites/items/material/0" &&
              ItemBook.IconPath("Material",2)=="sprites/items/material/2",
            "原版材料图标路径包含零号木材和石块");
        Check(ItemBook.IconPath("RangedWeapon",2)=="sprites/items/rangedweapon/2" &&
              ItemBook.IconPath("Liqiud",1202)=="sprites/items/liquid/1202",
            "远程武器和游戏液体枚举映射到对应资源目录");
        Check(ItemBook.IconPath("FaceMask",1300)=="sprites/character/humanfacemask/1300" &&
              ItemBook.IconPath("Clothing",10000)=="sprites/character/human/human10000",
            "面罩和服装使用各自的角色贴图路径");
        Check(ItemBook.IconPath("NotAnItemType",2)==null && ItemBook.IconPath("Material",-1)==null,
            "未知类型和负编号不构造无效的原版资源路径");
    }
}
