#requires -Version 7.2
# Whitelist the Workshop, author-kit and source files separately.
[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$project=Split-Path -Parent $PSScriptRoot
$manifest=Get-Content -LiteralPath (Join-Path $project 'docs\mod.json') -Raw -Encoding utf8 | ConvertFrom-Json
if($manifest.version -notmatch '^[0-9]+\.[0-9]+\.[0-9]+$'){throw 'Bad version'}
$version=$manifest.version
$name="ZedAutoPickup-$version"
$outDir=Join-Path $project 'release'
$kit=Join-Path $outDir $name
$upload='content/ZedAutoPickup'
$assembly=[Reflection.AssemblyName]::GetAssemblyName((Join-Path $project 'bin\ZedAutoPickup.dll'))
if($assembly.Name -ne 'ZedAutoPickup' -or $assembly.Version.ToString(3) -ne $version){throw 'Rebuild release first'}
$map=[ordered]@{
    "$upload/ZedAutoPickup.dll"='bin/ZedAutoPickup.dll'
    "$upload/mod.json"='docs/mod.json'
    "$upload/README.txt"='docs/README.txt'
    "$upload/NOTICE.txt"='docs/NOTICE.txt'
    'preview.jpg'='preview.jpg'
    'Workshop-BBCode.txt'='docs/Workshop-BBCode.txt'
    '发布指南.txt'='docs/发布指南.txt'
    'Make-WorkshopVdf.ps1'='build/Make-WorkshopVdf.ps1'
}
$sourceFiles=[Collections.Generic.List[string]]::new()
foreach($pattern in @('src/*.cs','tests/*.cs','tests/fixtures/RvFixture.cs','tests/Run.ps1',
        'build/build.ps1','build/Package.ps1','build/Make-WorkshopVdf.ps1',
        'verify/Check-Plugin.ps1','docs/BUILD.md','docs/NOTICE.txt','docs/README.txt','docs/Workshop-BBCode.txt',
        'docs/发布指南.txt','docs/mod.json','Pickup.ini','preview.jpg')) {
    $files=@(Get-ChildItem -Path (Join-Path $project $pattern) -File)
    if(!$files.Count){throw "Source missing $pattern"}
    foreach($file in $files){$sourceFiles.Add([IO.Path]::GetRelativePath($project,$file.FullName).Replace('\','/'))}
}
function Write-ProjectArchive([string]$root,[string[]]$names,[string]$target) {
    $fileStream=[IO.MemoryStream]::new()
    try {
        $zip=[IO.Compression.ZipArchive]::new($fileStream,'Create',$true,[Text.Encoding]::UTF8)
        try {
            foreach($item in $names) {
                $path=Join-Path $root $item
                [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$path,$item,'Optimal')
            }
        } finally { $zip.Dispose() }
        [IO.File]::WriteAllBytes($target,$fileStream.ToArray())
    } finally { $fileStream.Dispose() }
    Write-Output $target
}
[void][IO.Directory]::CreateDirectory((Join-Path $kit $upload))
foreach($pair in $map.GetEnumerator()) {
    $from=Join-Path $project $pair.Value
    $to=Join-Path $kit $pair.Key
    if($pair.Key.EndsWith('.txt')) {
        $lines=[IO.File]::ReadAllLines($from,[Text.Encoding]::UTF8)
        [IO.File]::WriteAllLines($to,$lines,[Text.UTF8Encoding]::new($false))
    } else { [IO.File]::Copy($from,$to,$true) }
}
$uploadEntries=@(Get-ChildItem -LiteralPath (Join-Path $kit 'content') -Force -File -Recurse)
if($uploadEntries.Count -ne 4){throw 'Unexpected files in local content directory. Review it before uploading.'}
if((Get-Item -LiteralPath (Join-Path $kit 'preview.jpg')).Length -ge 1MB){throw 'Preview too large'}
Write-ProjectArchive $kit $map.Keys (Join-Path $outDir "$name-Workshop.zip")
Write-ProjectArchive $project $sourceFiles (Join-Path $outDir "$name-source.zip")
