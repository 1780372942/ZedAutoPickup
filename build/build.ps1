#requires -Version 7.2
<#
  Offline Windows x64 build. Uses Roslyn provided by PowerShell 7 and .NET 6
  runtime metadata. No game, Steam client, SDK or package restore is started.
  Pass -CoreDir '...\BepInEx\core' or place these assemblies under build\refs.
  Use the Unity IL2CPP win-x64 build 6.0.0-be.793+dbc82f0 of BepInEx.
  Reference: https://builds.bepinex.dev/projects/bepinex_be
#>
[CmdletBinding()]
param(
    [switch]$Tests,
    [string]$InteropDir,
    [string]$CoreDir = (Join-Path $PSScriptRoot 'refs'),
    [string]$Net6Dir
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $PSScriptRoot
$assembly = if ($Tests) { 'PickupTests' } else { 'ZedAutoPickup' }
$dest = Join-Path $project $(if ($Tests) { 'testbin' } else { 'bin' })
$sourceDirs = @('src')
if ($Tests) { $sourceDirs += 'tests' }

if (-not $Net6Dir) {
    $installed = Join-Path $env:ProgramFiles 'dotnet\shared\Microsoft.NETCore.App'
    if (Test-Path -LiteralPath $installed) {
        $Net6Dir = Get-ChildItem -LiteralPath $installed -Directory |
            Where-Object { $_.Name -match '^6\.0\.\d+$' } |
            Sort-Object { [version]$_.Name } -Descending |
            Select-Object -First 1 -ExpandProperty FullName
    }
}
if (-not $Net6Dir -or -not (Test-Path -LiteralPath (Join-Path $Net6Dir 'System.Private.CoreLib.dll'))) {
    throw 'Missing .NET 6 x64 runtime. Provide -Net6Dir pointing to a 6.0.x runtime directory.'
}
$runtimeVer = [Reflection.AssemblyName]::GetAssemblyName((Join-Path $Net6Dir 'System.Private.CoreLib.dll')).Version
if ($runtimeVer.Major -ne 6) { throw "Expected the .NET 6 runtime, found $runtimeVer at $Net6Dir" }
$coreNames = @('BepInEx.Core','BepInEx.Unity.IL2CPP','BepInEx.Unity.Common','0Harmony','Il2CppInterop.Runtime','Il2CppInterop.Common')
$supportNames = @('MonoMod.RuntimeDetour','MonoMod.Backports','MonoMod.ILHelpers','MonoMod.Utils','Mono.Cecil','Iced','SemanticVersioning')
$coreFiles = foreach ($name in ($coreNames + $supportNames)) {
    $file = Join-Path $CoreDir "$name.dll"
    if (Test-Path -LiteralPath $file -PathType Leaf) {
        Get-Item -LiteralPath $file
    } elseif ($coreNames -contains $name) {
        throw "Missing $file. Pass -CoreDir pointing to BepInEx\core from BepInEx Unity IL2CPP win-x64 6.0.0-be.793."
    }
}
foreach ($lib in 'Microsoft.CodeAnalysis', 'Microsoft.CodeAnalysis.CSharp') {
    $compiler = Join-Path $PSHOME "$lib.dll"
    if (-not (Test-Path -LiteralPath $compiler)) { throw "Missing $compiler. Use a full PowerShell 7 distribution." }
    [void][Reflection.Assembly]::LoadFrom($compiler)
}
$refs = [Collections.Generic.List[Microsoft.CodeAnalysis.MetadataReference]]::new()
$runtimeFiles = Get-ChildItem -LiteralPath $Net6Dir -File -Filter '*.dll' |
    Where-Object { $_.Name -match '^(Microsoft\.|System\.|mscorlib\.|netstandard\.|WindowsBase\.)' -and $_.Name -notmatch '\.Native[.]' } |
    Sort-Object Name
foreach ($file in ($runtimeFiles + $coreFiles)) {
    $refs.Add([Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($file.FullName))
}

$parse = [Microsoft.CodeAnalysis.CSharp.CSharpParseOptions]::Default
if (-not $Tests) {
    if (-not $InteropDir) { $InteropDir=Join-Path (Split-Path -Parent $CoreDir) 'interop' }
    foreach ($name in 'Il2Cppmscorlib','UnityEngine.CoreModule','UnityEngine.IMGUIModule','UnityEngine.InputLegacyModule','UnityEngine.TextRenderingModule') {
        $path=(Get-Item -LiteralPath (Join-Path $InteropDir "$name.dll")).FullName
        $refs.Add([Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($path))
    }
    $parse = $parse.WithPreprocessorSymbols([string[]]@('GAME'))
}
if ($Tests) { $parse = $parse.WithPreprocessorSymbols([string[]]@('TESTS')) }
$trees = [Collections.Generic.List[Microsoft.CodeAnalysis.SyntaxTree]]::new()
foreach ($dir in $sourceDirs) {
    $folder = Join-Path $project $dir
    $sources = @(Get-ChildItem -LiteralPath $folder -File -Filter '*.cs' | Sort-Object Name)
    if ($sources.Count -eq 0) { throw "No source files under $folder." }
    foreach ($file in $sources) {
        $source = [IO.File]::ReadAllText($file.FullName, [Text.Encoding]::UTF8)
        $trees.Add([Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText(
            $source, $parse, "$dir/$($file.Name)", [Text.Encoding]::UTF8))
    }
}
$kind = if ($Tests) { [Microsoft.CodeAnalysis.OutputKind]::ConsoleApplication }
        else { [Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary }
$options = [Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new($kind).
    WithOptimizationLevel([Microsoft.CodeAnalysis.OptimizationLevel]::Release).
    WithDeterministic($true)
$compilation = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create($assembly, $trees, $refs, $options)
$stream = [IO.MemoryStream]::new()
try {
    $result = $compilation.Emit($stream)
    foreach ($diagnostic in $result.Diagnostics) {
        if ($diagnostic.Severity -in @('Error', 'Warning')) { Write-Warning ($diagnostic.ToString()) }
    }
    if (-not $result.Success) { throw "$assembly compilation failed. No new binary was written." }
    [void][IO.Directory]::CreateDirectory($dest)
    $outDll = Join-Path $dest "$assembly.dll"
    [IO.File]::WriteAllBytes($outDll, $stream.ToArray())
} finally {
    $stream.Dispose()
}
if ($Tests) {
    $runtimeConfig = '{"runtimeOptions":{"tfm":"net6.0","framework":{"name":"Microsoft.NETCore.App","version":"6.0.0"}}}'
    [IO.File]::WriteAllText((Join-Path $dest "$assembly.runtimeconfig.json"), $runtimeConfig)
    foreach ($file in $coreFiles) { Copy-Item -LiteralPath $file.FullName -Destination $dest -Force }
}
Write-Output "Built $outDll"
