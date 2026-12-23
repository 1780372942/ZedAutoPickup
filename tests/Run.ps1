#requires -Version 7.2
<#
Run after build/build.ps1 and build/build.ps1 -Tests. Three processes load
the same shipping plugin and test runner. The optional Workshop fixture is
absent, loaded before Attach, or loaded while a player is already in a car.
#>
[CmdletBinding()]
param(
    [string]$Plugin = (Join-Path $PSScriptRoot '..\bin\ZedAutoPickup.dll'),
    [string]$TestDll = (Join-Path $PSScriptRoot '..\testbin\PickupTests.dll'),
    [string]$Config = (Join-Path $PSScriptRoot '..\Pickup.ini'),
    [string]$Net6Dir
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
foreach ($path in $Plugin,$TestDll,$Config) {
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "Missing $path. Build the plugin and the -Tests target before running tests."
    }
}
$Plugin = (Get-Item -LiteralPath $Plugin).FullName
$TestDll = (Get-Item -LiteralPath $TestDll).FullName
$Config = (Get-Item -LiteralPath $Config).FullName
if (-not $Net6Dir) {
    $installed = Join-Path $env:ProgramFiles 'dotnet\shared\Microsoft.NETCore.App'
    $Net6Dir = Get-ChildItem -LiteralPath $installed -Directory |
        Where-Object { $_.Name -match '^6\.0\.\d+$' } |
        Sort-Object { [version]$_.Name } -Descending |
        Select-Object -First 1 -ExpandProperty FullName
}
if (-not $Net6Dir) { throw 'A .NET 6 x64 runtime is required.' }
foreach ($name in 'Microsoft.CodeAnalysis','Microsoft.CodeAnalysis.CSharp') {
    [void][Reflection.Assembly]::LoadFrom((Join-Path $PSHOME "$name.dll"))
}
$refs = [Collections.Generic.List[Microsoft.CodeAnalysis.MetadataReference]]::new()
foreach ($name in 'System.Private.CoreLib.dll','System.Runtime.dll','System.Collections.dll') {
    $refs.Add([Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile((Join-Path $Net6Dir $name)))
}
$refs.Add([Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($TestDll))
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'fixtures\RvFixture.cs'))
$trees = [Microsoft.CodeAnalysis.SyntaxTree[]]@([Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($source))
$options = [Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new(
    [Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary).WithDeterministic($true)
$build = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('ZedMobileBase',$trees,$refs,$options)
$temp = Join-Path $PSScriptRoot ('mock-'+[Guid]::NewGuid().ToString('N'))
$fixture = Join-Path $temp 'ZedMobileBase.dll'
$buffer = [IO.MemoryStream]::new()
try {
    $result = $build.Emit($buffer)
    if (-not $result.Success) { throw ($result.Diagnostics -join [Environment]::NewLine) }
    [void][IO.Directory]::CreateDirectory($temp)
    [IO.File]::WriteAllBytes($fixture,$buffer.ToArray())
    & dotnet $TestDll $Plugin $Config
    if ($LASTEXITCODE -ne 0) { throw 'No-RV checks failed.' }
    & dotnet $TestDll $Plugin $Config $fixture
    if ($LASTEXITCODE -ne 0) { throw 'RV checks failed.' }
    & dotnet $TestDll $Plugin $Config $fixture --late-rv
    if ($LASTEXITCODE -ne 0) { throw 'Delayed RV loading checks failed.' }
} finally {
    $buffer.Dispose()
    if ([IO.File]::Exists($fixture)) { [IO.File]::Delete($fixture) }
    if ([IO.Directory]::Exists($temp)) { [IO.Directory]::Delete($temp) }
}
