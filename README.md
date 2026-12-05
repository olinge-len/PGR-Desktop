# PGR Desktop

一个用 Unity 制作的 Windows 桌面应用，灵感来自《战双帕弥什》的角色大厅。把时钟、常用程序、运行中的窗口和 Windows 快速设置放到同一个桌面界面里，根据习惯切换经典布局或 MiniDock。

[下载 Windows x64 先行版](https://github.com/olinge-len/PGR-Desktop/releases/tag/v0.1.0) · [反馈问题](https://github.com/olinge-len/PGR-Desktop/issues) · [第三方许可证](docs/third-party-notices.md)

![PGR Desktop 社区版的设置界面](docs/community-settings.png)

## 两套桌面布局

| 布局 | 用法 |
| --- | --- |
| **经典布局** | 用带动画的圆盘打开分类启动器。类别默认折叠，可右键新增类别、从文件选择器添加快捷方式，或移除已有条目。界面还能调整颜色、大小、位置和倾斜角度。 |
| **MiniDock** | 使用 Wangcy 的 MiniDock 切换运行中的窗口，使用其原有的 Dock 动画和设置。可从 PGR Desktop 的设置页打开 MiniDock 设置。 |

在全屏应用之间切换时，可按 **Ctrl + Alt + P** 返回 PGR Desktop。快捷设置提供系统音量和受支持设备的亮度滑块，以及 Wi‑Fi、蓝牙和其他常用 Windows 功能。配色、窗口大小、布局和开机自启动都可从设置页调整。

## 安装与卸载

1. 在 [v0.1.0 先行版](https://github.com/olinge-len/PGR-Desktop/releases/tag/v0.1.0) 下载 `PGR_Desktop_Community.msi`。适用于 Windows 10 和 Windows 11 的 x64 设备。
2. 打开安装包，可在安装向导中选择目录。安装后，从开始菜单打开 **PGR Desktop Community**。右上角的 **设置** 可切换布局，也可从这里退出应用。
3. 在 Windows 的 **设置 → 应用 → 已安装的应用** 中找到 **PGR_Desktop Community 先行版** 即可卸载。

安装包附带 `SHA256SUMS.txt`。如需校验，在下载目录运行 `Get-FileHash .\PGR_Desktop_Community.msi -Algorithm SHA256` 并比对文件中的哈希值。

设置、快捷方式和进度保存在 `%USERPROFILE%\AppData\LocalLow\olinge\PGR Desktop Community`。卸载会移除程序和开机自启动项，保留本地设置。商店的输入计数功能只汇总按键和鼠标按下次数，次数和进度保存在本机。

## 社区版包含什么

可直接运行的公开版本使用程序绘制的演示画面。商店、角色和场景的系统代码随项目公开，从《战双帕弥什》提取的原版模型、贴图、动画、语音、场景及 UI 素材没有随源码或安装包分发。因此，角色动作、配音和商品展示需要配套资源。实时画面滤镜需要接入 3D 舞台。

《战双帕弥什》的游戏素材及相关权利归各自权利人所有。PGR Desktop 是由 **olinge** 维护的非官方同人项目。

## 从源码构建

安装 **Unity 2022.3.52f1c1**，并确保可以构建 Windows x64 Standalone Player。克隆仓库后，可以用 Unity Hub 打开项目，从 `Assets/Scenes/Home.unity` 进入演示场景。也可以在 PowerShell 中从仓库根目录构建：

```powershell
git clone https://github.com/olinge-len/PGR-Desktop.git
cd PGR-Desktop

# 改成自己的 Unity.exe 安装路径
$unity = 'C:\Program Files\Unity\Hub\Editor\2022.3.52f1\Editor\Unity.exe'
& $unity -batchmode -quit -projectPath "$PWD" -executeMethod PGRDesktop.Build.Windows -logFile "$PWD\unity-build.log"
```

输出目录为 `artifacts/win64/`，主程序是 `PGRDesktop.exe`。MiniDock 的源码、集成补丁与 Windows 构建文件位于 [`tools/PGRDesktop/MiniDock/`](tools/PGRDesktop/MiniDock/)。使用 WiX 6 制作 MSI 的步骤见 [构建与打包](docs/build-windows.md)。

欢迎提交桌面布局、Windows 集成、渲染和文档相关的 Issue 或 PR。报告问题时，请附上系统版本、应用版本和复现步骤。

## 致谢与许可证

特别感谢 **Wangcy** 开源 MiniDock。PGR Desktop 集成了 MiniDock 2.9.2，保留其工程、窗口切换、动效与设置体验，并为 PGR Desktop 补充了独立配置目录和进程生命周期集成。喜欢这套 Dock 的话，也可以直接体验上游版本。 [MiniDock 官方主页](https://wang01116.github.io/MiniDock/) · [MiniDock 源码](https://github.com/wang01116/MiniDock)

感谢 **lilxyzw** 开源 lilToon，以及 **RED_SIM** 提供 VRC Light Volumes。本项目原创代码和文档采用 [MIT 许可证](LICENSE)，第三方组件沿用各自许可证。 [第三方许可证与修改说明](docs/third-party-notices.md)
