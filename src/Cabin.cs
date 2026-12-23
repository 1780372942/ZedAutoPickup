using System;
using System.Reflection;

namespace ZedAutoPickup;

// Optional adapter for the Workshop plugin. No linking against the RV DLL or
// guessing by vehicle name/proximity. All probes run on the Unity main thread.
internal sealed class Cabin
{
    const BindingFlags Static=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static;
    readonly PropertyInfo inside,active,transition;
    readonly MethodInfo isRv,busy;
    Cabin(PropertyInfo inside,PropertyInfo active,PropertyInfo transition,MethodInfo isRv,MethodInfo busy)
    {
        this.inside=inside;this.active=active;this.transition=transition;this.isRv=isRv;this.busy=busy;
    }
    internal static Cabin Find(Game g)
    {
        foreach(var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            if(!string.Equals(assembly.GetName().Name,"ZedMobileBase",StringComparison.OrdinalIgnoreCase))continue;
            try
            {
                Type Get(string type)=>assembly.GetType("ZedMobileBase."+type,false);
                var instance=Get("Plugin")?.GetProperty("Instance",Static);
                if(instance!=null && instance.GetValue(null)==null)continue;
                var inside=Get("RvInterior")?.GetProperty("IsInside",Static);
                var active=Get("RvInterior")?.GetProperty("ActiveVehicle",Static);
                var isRv=Get("RvVehicle")?.GetMethod("IsRv",Static,null,new[]{g.Vehicle},null);
                var transition=Get("RvCabinTransition")?.GetProperty("IsActive",Static);
                var busy=Get("RvWarehouseNative")?.GetMethod("IsBusy",Static,null,new[]{g.Inventory},null);
                if(inside?.PropertyType!=typeof(bool) || !inside.CanRead || active==null || !active.CanRead ||
                   !g.Vehicle.IsAssignableFrom(active.PropertyType) || isRv?.ReturnType!=typeof(bool) ||
                   (transition!=null && transition.PropertyType!=typeof(bool)) ||
                   (busy!=null && busy.ReturnType!=typeof(bool)))continue;
                Plugin.Info("已启用《末日房车》联动，版本 "+assembly.GetName().Version);
                return new Cabin(inside,active,transition,isRv,busy);
            }
            catch(Exception e){Plugin.DebugLog("可选房车接口无法使用 "+e.GetBaseException().Message);}
        }
        return null;
    }
    internal bool Transition=>transition?.GetValue(null) is true;
    internal bool Inside=>inside.GetValue(null) is true;
    internal object Current=>active.GetValue(null);
    internal bool Recognises(object car)=>car!=null && isRv.Invoke(null,new[]{car}) is true;
    internal bool Busy(object inventory)=>busy?.Invoke(null,new[]{inventory}) is true;
}
