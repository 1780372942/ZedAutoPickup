#requires -Version 5.1
# 从发布包根目录生成本机的 workshop.vdf。不会登录、运行 Steam 或上传内容。
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function ConvertTo-WorkshopVdfString {
    param([Parameter(Mandatory)][string]$Value)
    if ($Value -match '[\x00-\x1F\x7F]') {
        throw 'VDF 字段含有无法安全写入的控制字符。'
    }
    return '"' + $Value.Replace('\', '\\').Replace('"', '\"') + '"'
}

$destination = Join-Path $PSScriptRoot 'workshop.vdf'
if (Test-Path -LiteralPath $destination) {
    Write-Warning 'workshop.vdf 已存在，未覆盖。请保留 SteamCMD 回写的 publishedfileid，更新时核对 title、contentfolder 和指向 preview.jpg 的 previewfile。'
    return
}

$content = Join-Path $PSScriptRoot 'content'
$plugin = Join-Path $content 'ZedAutoPickup\ZedAutoPickup.dll'
$preview = Join-Path $PSScriptRoot 'preview.jpg'
$source = Join-Path $PSScriptRoot 'Workshop-BBCode.txt'
foreach ($path in @($plugin, $preview, $source)) {
    if (-not (Test-Path -LiteralPath $path -PathType Leaf) -or (Get-Item -LiteralPath $path).Length -eq 0) {
        throw "发布文件缺失或为空，请将脚本放在完整发布包的根目录。请检查 $path"
    }
}

# Windows PowerShell 5.1 通过脚本的 UTF-8 BOM 识别中文。输出 VDF 统一为 UTF-8 无 BOM。
$utf8 = [System.Text.UTF8Encoding]::new($false, $true)
$description = $utf8.GetString([System.IO.File]::ReadAllBytes($source)).TrimStart([char]0xFEFF).Trim()
if ([string]::IsNullOrWhiteSpace($description)) { throw 'Workshop-BBCode.txt 没有正文。' }
# Valve 的 SteamCMD 示例只展示单行字段。短正文合并成一行，长文保留在原文件中。
$description = ($description -replace '[\r\n\t]+', ' ').Trim()
if ($utf8.GetByteCount($description) -gt 900) {
    $description = '《更好用的自动拾取》支持按分类和单件物品设置白名单。需先安装代码模组加载器（工坊 ID 3834614258）。步行可独立使用，末日房车（工坊 ID 3842730326）为可选联动。'
    Write-Warning '正文较长，VDF 采用单行简介。首次上传后可在工坊编辑页面粘贴 Workshop-BBCode.txt 全文。后续更新如需保留网页正文，请先从 VDF 移除 description 行。'
}

# https://partner.steamgames.com/doc/features/workshop/implementation
$values = [ordered]@{
    appid           = '1211600'
    publishedfileid = '0'
    contentfolder   = $content
    previewfile     = $preview
    visibility      = '2'
    title           = '更好用的自动拾取'
    description     = $description
}
$lines = @(
    '"workshopitem"'
    '{'
    foreach ($key in $values.Keys) {
        '    "{0}"    {1}' -f $key, (ConvertTo-WorkshopVdfString $values[$key])
    }
    '}'
)
$bytes = $utf8.GetBytes(($lines -join [Environment]::NewLine) + [Environment]::NewLine)
# CreateNew 也可防止两次同时运行时误覆盖已有 ID。
$stream = [System.IO.File]::Open($destination, [System.IO.FileMode]::CreateNew, [System.IO.FileAccess]::Write, [System.IO.FileShare]::None)
try {
    $stream.Write($bytes, 0, $bytes.Length)
} finally {
    $stream.Dispose()
}
Write-Output "已生成私密新条目的本地配置 $destination"
Write-Output '尚未上传。首次上传成功后请保留此文件及 SteamCMD 回写的 publishedfileid。'
