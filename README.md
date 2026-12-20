# PGR Desktop

PGR Desktop 是一个以《战双帕弥什》角色大厅为灵感的 Windows 桌面应用。它把大厅场景与角色展示、桌面启动器和常用 Windows 快捷设置放在同一界面中。

**v0.2.0 更新内容**见[更新说明](docs/release-notes-v0.2.0.md)。适用于 Windows 10 / 11 x64。

## 桌面和大厅

- 提供原生桌面、MiniDock 和可选的二创 PGR Panel 三种桌面 UI。
- 大厅可在机库、家园和婚礼殿堂之间切换。安装匹配内容组件后，可选择角色、涂装与配音。
- 设置包括帧率上限、垂直同步、语音与字幕、待机壁纸及外观选项。
- **Ctrl + Alt + P** 是使用 MiniDock 时返回 PGR Desktop 的快捷键。
- 组件通过 PGR Desktop 主体安装器选择安装、升级或移除。各包内容与依赖见安装资源随附的组件 README。

0.1.0 用户设置与商城进度已在先前的升级中成功迁移。更新前可另行备份
%USERPROFILE%\AppData\LocalLow\olinge\PGR Desktop Community。

## 源码与资源

本仓库公开 Unity 项目、应用源码、构建工具和发行说明。《战双帕弥什》的模型、贴图、动画、配音、场景等私有游戏资源不随仓库提供。因此克隆后的公开源码不含 0.2.0 成品使用的角色资源包。完整资源组件随应用安装资源单独分发。

项目包含原创代码、第三方组件以及依赖配套资源的构建入口。第三方许可证和修改记录见 [docs/third-party-notices.md](docs/third-party-notices.md)。

## 从源码打开

使用 **Unity 2022.3.52f1c1** 打开仓库，在 Windows x64 上构建。公开源码没有随附游戏资源，角色内容的本地构建需要用户另行准备未随仓库分发的配套资源。

从 Unity Hub 打开项目后，可以进入 Assets/Scenes/Home.unity。Windows 构建入口在 Assets/Editor/WindowsBuild.cs。独立资源组件与主体安装器的构建脚本在 tools/PGRDesktop/release/。

## 反馈和许可

欢迎通过 [GitHub Issues](https://github.com/olinge-len/PGR-Desktop/issues) 提交问题。

PGR Desktop 是由 **olinge** 维护的非官方同人项目。《战双帕弥什》素材及相关权利归各自权利人所有。原创代码和文档采用 [MIT 许可证](LICENSE)，第三方组件使用其各自的许可证。
