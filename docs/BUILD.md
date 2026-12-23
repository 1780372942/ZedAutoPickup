# 更好用的自动拾取 v1.0.1

独立的 ZED ZONE Windows x64 代码模组。入口为 `ZedAutoPickup.Plugin`，GUID 为 `zedzone.autopickup.whitelist`。游戏运行环境来自[代码模组加载器](https://steamcommunity.com/sharedfiles/filedetails/?id=3834614258)。编译时无需房车 DLL，源码包不含游戏、BepInEx、房车或旧整合版的二进制文件。

## 环境

- Windows x64、完整 PowerShell 7.2 或更高版本，需包含 Microsoft.CodeAnalysis 和 Microsoft.CodeAnalysis.CSharp。
- .NET 6 x64 运行时和 dotnet 命令。若不在默认目录，可向编译脚本与测试脚本传入 `-Net6Dir`。
- 与实际游戏配套的 BepInEx Unity IL2CPP 6.0.0-be.793 的 core 目录和启动游戏后生成的 interop 目录。目录不相邻时给构建脚本传 `-InteropDir`。
- 打包时从项目根目录读取工坊封面 `preview.jpg`。

## 从源代码包根目录运行

在 PowerShell 7 中将游戏目录改为实际安装位置。

```powershell
$ErrorActionPreference = 'Stop'
$core = 'D:\SteamLibrary\steamapps\common\ZED ZONE\BepInEx\core'
& .\build\build.ps1 -CoreDir $core
& .\build\build.ps1 -CoreDir $core -Tests
& .\tests\Run.ps1
& .\verify\Check-Plugin.ps1 -CoreDir $core
& .\build\Package.ps1
```

如需核对某个房车版本，可向 Check-Plugin.ps1 额外传入 `-RvPath` 并指定 [ZedMobileBase.dll](https://steamcommunity.com/sharedfiles/filedetails/?id=3842730326) 的本机路径。这一步只读元数据。

`bin/ZedAutoPickup.dll` 为 GAME 编译目标。生成的测试宿主位于 testbin。Run.ps1 在临时目录中另编译一份独立的房车模拟 DLL，分别运行无房车、已加载房车和晚加载房车这三个进程。测试使用模拟游戏对象并通过 Harmony 调用正式 DLL 的逻辑。部分面板规则测试使用同源编译的类型。模拟进程无法验证 Unity 实际渲染、鼠标输入焦点、Steam 上传、存档行为或真人联机同步。

## 维护

- Plugin.cs 处理首次配置、生命周期、快捷键隔离和旧版冲突。更新默认配置时同步更新根目录 Pickup.ini 与玩家说明。
- Cabin.cs 按程序集和接口识别可选房车。Collector.cs 决定目标、开关、主机限制和进出车等待。Scanner.cs、Corpses.cs、Transfer.cs 处理地面、尸体与转存。
- ExteriorGround.cs 只在单人生活舱内核验车外休眠的地面物品。必须同时匹配区块中的实体和数据记录。使用游戏移除接口后再核对两份来源，防止重复入库。
- Settings.cs、Categories.cs、PanelRules.cs 控制分类和例外。ItemBook.cs 与 ItemArtwork.cs 读取游戏目录中的运行时物品与图标。PickupPanel.cs、Pages.cs、ItemGrid.cs 与 PanelLayout.cs 负责独立 UI。
- 测试模拟程序集只允许在测试进程使用。打包脚本只收录指定文件。请保留 docs/NOTICE.txt，勿将测试宿主、个人配置、游戏图标、订阅模组或 BepInEx 依赖一起发布。
- 使用说明、页面文案和工坊操作见 docs 目录。脚本不会登录、上传或修改游戏安装。
