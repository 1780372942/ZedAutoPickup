#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$CoreDir,
    [string]$PluginPath=(Join-Path $PSScriptRoot '..\bin\ZedAutoPickup.dll'),
    [string]$RvPath
)
Set-StrictMode -Version Latest
$ErrorActionPreference='Stop'
[void][Reflection.Assembly]::LoadFrom((Join-Path $CoreDir 'Mono.Cecil.dll'))
$resolver=[Mono.Cecil.DefaultAssemblyResolver]::new()
$resolver.AddSearchDirectory($CoreDir)
$rp=[Mono.Cecil.ReaderParameters]::new()
$rp.AssemblyResolver=$resolver
function Get-PluginFields($type,$name) {
    $attributes=@($type.CustomAttributes | Where-Object { $_.AttributeType.Name -eq $name })
    if($attributes.Count -ne 1){throw "Expected one $name"}
    $attributes[0].ConstructorArguments | ForEach-Object {$_.Value}
}
function Confirm-RvMethod($module,$class,$method,$returnType,$parameter) {
    $t=$module.GetType("ZedMobileBase.$class")
    if(!$t){throw "Missing $class"}
    $matchesFound=@($t.Methods | Where-Object {
        $_.Name -ceq $method -and $_.IsStatic -and $_.ReturnType.FullName -ceq $returnType -and
        (($_.Parameters.Count -eq 0 -and !$parameter) -or
            ($_.Parameters.Count -eq 1 -and $_.Parameters[0].ParameterType.FullName -ceq $parameter))
    })
    if ($matchesFound.Count -ne 1) {throw "Missing or changed RV interface $class.$method"}
}
$assembly=[Mono.Cecil.AssemblyDefinition]::ReadAssembly((Get-Item -LiteralPath $PluginPath).FullName,$rp)
$core=[Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $CoreDir 'BepInEx.Core.dll'),$rp)
$rv=$null
try {
    $module=$assembly.MainModule
    $manifest=Get-Content -LiteralPath (Join-Path $PSScriptRoot '..\docs\mod.json') -Raw -Encoding utf8 | ConvertFrom-Json
    if($assembly.Name.Name -ne 'ZedAutoPickup' -or !$manifest.enabled){throw 'Wrong assembly or manifest'}
    $entry=$module.GetType('ZedAutoPickup.Plugin')
    $meta=Get-PluginFields $entry 'BepInPlugin'
    $dependency=Get-PluginFields $entry 'BepInDependency'
    $processName=Get-PluginFields $entry 'BepInProcess'
    $enum=$core.MainModule.GetType('BepInEx.BepInDependency').NestedTypes | Where-Object Name -eq 'DependencyFlags'
    $soft=($enum.Fields | Where-Object Name -eq 'SoftDependency').Constant
    if($meta[0] -cne 'zedzone.autopickup.whitelist' -or $meta[1] -cne $manifest.name -or
        $meta[2] -cne $manifest.version -or $assembly.Name.Version.ToString(3) -ne $meta[2] -or $processName -cne 'ZEDZONE.exe'){
        throw 'Invalid plugin identity, version or process binding'
    }
    if($dependency[0] -cne 'zedzone.mobilebase.rv' -or $dependency[1] -ne $soft){throw 'RV must be a soft dependency'}
    $other=@($module.AssemblyReferences | Where-Object {
        $_.Name -notmatch '^(System\.|UnityEngine\.|BepInEx\.|Il2CppInterop\.|Il2Cppmscorlib$|0Harmony$)'})
    if($other.Count -gt 0){throw ("Unexpected hard dependency " + ($other.Name -join ', '))}
    foreach($name in 'PickupPanel','Desk','Collector','Corpses','Cabin','PanelRules'){
        if(!$module.GetType("ZedAutoPickup.$name")){throw "Missing release type $name"}
    }
    if($module.GetType('Scenarios') -or $module.GetType('ZedMobileBase.Fixture')){throw 'Test code in release'}
    Write-Output "Plugin OK  $($meta -join ' / ')  $processName  SoftDependency=$($dependency[0])"
    if($RvPath) {
        $rv=[Mono.Cecil.AssemblyDefinition]::ReadAssembly((Get-Item -LiteralPath $RvPath).FullName,$rp)
        $m=$rv.MainModule
        $info=Get-PluginFields ($m.GetType('ZedMobileBase.Plugin')) 'BepInPlugin'
        if($rv.Name.Name -cne 'ZedMobileBase' -or $info[0] -cne $dependency[0]){throw 'Wrong RV identity'}
        Confirm-RvMethod $m Plugin get_Instance ZedMobileBase.Plugin ''
        Confirm-RvMethod $m RvInterior get_IsInside System.Boolean ''
        Confirm-RvMethod $m RvInterior get_ActiveVehicle BasicVehicle ''
        Confirm-RvMethod $m RvVehicle IsRv System.Boolean BasicVehicle
        Confirm-RvMethod $m RvCabinTransition get_IsActive System.Boolean ''
        Confirm-RvMethod $m RvWarehouseNative IsBusy System.Boolean InventoryData
        Write-Output "RV metadata OK  $($info -join ' / ')  6 static interfaces"
    }
} finally {
    if($rv){$rv.Dispose()}
    $assembly.Dispose()
    $core.Dispose()
    $resolver.Dispose()
}
