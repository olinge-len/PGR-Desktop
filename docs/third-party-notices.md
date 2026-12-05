# 第三方组件与许可证

## MiniDock 2.9.2

- 作者为 **Wangcy**，采用 MIT 许可证。 [上游项目](https://github.com/wang01116/MiniDock) · [v2.9.2 版本](https://github.com/wang01116/MiniDock/releases/tag/v2.9.2) · [许可证原文](../tools/PGRDesktop/MiniDock/bin/LICENSE)
- 固定版本的源码压缩包与发布所用的 Windows 二进制随仓库提供。 [MiniDock 集成目录](../tools/PGRDesktop/MiniDock/)
- 本项目的补丁将 MiniDock 配置写入 PGR 的独立存档目录，为宿主加入打开设置与退出的消息，并让捆绑模式下的自启动、守护及更新随 PGR Desktop 管理。Dock 的界面、动画与窗口管理来自上游。 [集成补丁](../tools/PGRDesktop/MiniDock/pgr-integration.patch)
- 可运行 `Build-MiniDock.ps1` 并通过 `-Toolchain` 指定 MinGW-w64 的 `bin` 目录重新构建。 [构建脚本](../tools/PGRDesktop/MiniDock/Build-MiniDock.ps1)

## lilToon

- 作者为 **lilxyzw**，采用 MIT 许可证。 [上游项目](https://github.com/lilxyzw/lilToon) · [许可证原文](../Assets/lilToon/LICENSE)
- 随 lilToon 分发的 **VRC Light Volumes** 代码由 **RED_SIM** 提供，采用 MIT 许可证。 [许可证原文](../Assets/lilToon/Shader/Includes/VRC%20Light%20Volumes/license.txt)

## Unity

项目通过 Unity Package Manager 获取 `Packages/manifest.json` 声明的 Unity 组件。Unity 编辑器、运行时和软件包各自适用 Unity 的许可条款。 [Unity 法律条款](https://unity.com/legal)

## 游戏素材

本项目受《战双帕弥什》启发。公开仓库及社区安装包使用程序绘制的示例界面和项目图标，来自游戏的素材权利归原权利人所有。
