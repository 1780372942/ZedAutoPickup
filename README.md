# 更好用的自动拾取 · ZedAutoPickup

[Steam 创意工坊订阅](https://steamcommunity.com/sharedfiles/filedetails/?id=3861527931) · [玩家手册](docs/README.txt) · [编译与测试](docs/BUILD.md) · [第三方署名](docs/NOTICE.txt)

《隔离区》（ZED ZONE）Windows x64 独立模组，当前版本 **1.0.1**。步行时按白名单捡取附近的地面物品，也可以开启自动搜尸。只想收材料和绷带时，勾选整个「材料」分类，再到「医疗」里单独勾选绷带即可。取消某件物品的勾选就能把它排除，哪怕所属分类已全选。

<img src="preview.jpg" alt="更好用的自动拾取模组封面" width="420">

## 进入游戏

1. 在 Steam 订阅[本模组](https://steamcommunity.com/sharedfiles/filedetails/?id=3861527931)和[代码模组加载器](https://steamcommunity.com/sharedfiles/filedetails/?id=3834614258)。首次使用加载器需要按它的说明运行一次安装程序。已安装旧整合版 `RVAutoPickup` 的玩家请先停用旧版，避免重复加载。
2. 进入存档，按 **Shift + F4** 打开白名单。默认选中「材料」，可整类勾选、搜索物品或设置单品例外。选择是否自动搜查感染者尸体，点击「保存并应用」。
3. 按 **F4** 开启或暂停拾取。设置会保留，每次启动游戏后需重新开启。手动编辑配置后，按 **Ctrl + F4** 重新读取。

## 物品会去哪里？

| 玩家位置 | 使用的清单 | 收纳位置 |
| --- | --- | --- |
| 步行，包括站在房车旁边 | 人物背包 | 人物背包 |
| 坐进兼容的末日房车或进入对应生活舱 | 房车储物 | 这辆房车的车尾 |

[末日房车](https://steamcommunity.com/sharedfiles/filedetails/?id=3842730326)是可选联动。没有安装时，人物拾取可独立使用。车尾空间不足会跳过整组物品，避免把它们塞进人物背包。搜尸只取白名单内的物品，其他物品留在原处。

## 从源码构建

需要 PowerShell 7.2+、.NET 6 x64，以及加载器安装后生成的 BepInEx `core` 和 `interop` 目录。仓库不包含游戏、加载器或房车的 DLL。准备好依赖后，在仓库根目录运行下列命令，并将示例路径改为自己的安装路径。

```powershell
$core = 'D:\SteamLibrary\steamapps\common\ZED ZONE\BepInEx\core'
& .\build\build.ps1 -CoreDir $core
& .\build\build.ps1 -CoreDir $core -Tests
& .\tests\Run.ps1
& .\verify\Check-Plugin.ps1 -CoreDir $core
```

生成的插件位于 `bin/ZedAutoPickup.dll`。[构建指南](docs/BUILD.md)介绍了自定义依赖目录、测试和打包方式。[Pickup.ini](Pickup.ini) 是默认配置样例，游戏实际读取 `BepInEx\config\ZedAutoPickup\Pickup.ini`。

## 测试范围

离线测试覆盖未安装房车、已加载房车和稍后加载房车三种情况。1.0.1 也已在单人新存档中做过有、无房车的无窗口测试。联机仅允许房主启用拾取，尚未实测真人联机、鼠标操作和不同分辨率下的界面。
