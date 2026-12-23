// Compile separately as ZedMobileBase.dll. The no-RV process must never load it.
namespace ZedMobileBase;

public sealed class Plugin
{
    public static Plugin Instance { get; }=new();
}
public static class RvInterior
{
    public static bool IsInside { get; internal set; }
    public static BasicVehicle ActiveVehicle { get; internal set; }
}
public static class RvVehicle
{
    internal static BasicVehicle Motorhome;
    public static bool IsRv(BasicVehicle vehicle)=>vehicle!=null && vehicle==Motorhome;
}
public static class RvCabinTransition
{
    public static bool IsActive { get; internal set; }
}
public static class RvWarehouseNative
{
    internal static InventoryData Busy;
    public static bool IsBusy(InventoryData stock)=>stock!=null && stock==Busy;
}
public static class Fixture
{
    public static void Set(BasicVehicle motorhome,bool inside,bool transitioning,bool busy)
    {
        RvVehicle.Motorhome=motorhome;
        RvInterior.IsInside=inside;
        RvInterior.ActiveVehicle=inside?motorhome:null;
        RvCabinTransition.IsActive=transitioning;
        RvWarehouseNative.Busy=busy?motorhome.vehicleData.inventoryData:null;
    }
}
