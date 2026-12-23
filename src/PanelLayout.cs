using System;
using System.IO;
using System.Globalization;
namespace ZedAutoPickup;

internal static class PanelLayout
{
    internal const int Normal=110,Small=80,Large=140;
    internal static float Scale(int width,int height,int percent)
    {
        // Stock UI is authored at 960 x 540 using CanvasScaler.Expand.
        float canvas=Math.Min(width/960f,height/540f);
        float desired=Math.Max(0.85f,canvas*0.5f)*Math.Clamp(percent,Small,Large)/100f;
        return Math.Max(.01f,Math.Min(desired,Math.Min((width-28)/992f,(height-28)/660f)));
    }
    static string FileName=>Path.Combine(Path.GetDirectoryName(Plugin.ConfigPath),"PanelScale.txt");
    internal static int Read()
    {
        try
        {
            if(File.Exists(FileName) && int.TryParse(File.ReadAllText(FileName),out int n)
                && n>=Small && n<=Large && n%10==0)return n;
        }
        catch(Exception e){Plugin.DebugLog("无法读取界面缩放 "+e.Message);}
        return Normal;
    }
    internal static void Store(int percent)
    {
        File.WriteAllText(FileName,Math.Clamp(percent,Small,Large).ToString(CultureInfo.InvariantCulture));
    }
}
