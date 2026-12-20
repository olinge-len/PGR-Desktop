# 第三方组件说明

## MiniDock

- 来源为 [Wangcy 的 MiniDock 2.9.2](https://github.com/wang01116/MiniDock/releases/tag/v2.9.2)，采用 MIT 许可证，完整许可证随源码包和 Windows 发行版附带。
- [PGR 接入补丁](../tools/PGRDesktop/MiniDock/pgr-integration.patch) 将配置写入 PGR 用户存档，增加设置与退出消息，并让 Dock 随 PGR 的生命周期运行。捆绑模式的自启动、守护及原地更新由 PGR 接管。
- 从固定版本源码重新编译可运行 `tools/PGRDesktop/MiniDock/Build-MiniDock.ps1`，并通过 `-Toolchain` 指定 MinGW-w64 的 `bin` 目录。

## lilToon

- 来源：https://github.com/lilxyzw/lilToon
- 许可证：MIT，许可证随 `Assets/lilToon/` 保留。

## PrimoToon（试渲染）

- 来源：https://github.com/festivities/PrimoToon
- 固定 revision：`12d42095035edf879a45b3e7a679a6ab86fc081d`
- 许可证：GPL-3.0，原文随 `Assets/PrimoToon/LICENSE` 保留。
- 导入文件：`PrimoToon.shader`、`PrimoToon-inputs.hlsli`、`PrimoToon-main.hlsl`、`PrimoToon-helpers.hlsl`、`PrimoToon-outlines.hlsl`、`PrimoToon-shadows.hlsl`、`LICENSE`。
- 本地修改：2026-11-12 移除 `PrimoToon.shader` 末尾的 `CustomEditor "Thry.ShaderEditor"`，试渲染不导入整套 ThryEditor。
- 本地修改：2026-11-17 在 `PrimoToon.shader` / `PrimoToon-main.hlsl` 增加战双 HairHET 贴图、强度参数及 `RGB × alpha × 强度` 叠加；默认强度为 0，只由适配材质启用。
- 2026-11-20 在同两份文件中增加独立的战双面部色阶采样，并按原 HairHET 材质的源 alpha 改为透明混合。面部色阶默认关闭，由红莲材质预设启用。
- 2026-11-20 在同两份文件中增加红莲衣服和身体的阴影过渡，接入 Unity 法线解码、网格切线以及原遮蔽贴图。该过渡默认关闭，由红莲材质预设启用。
- 未导入任何示例模型、贴图或其他游戏资源。战双私有资源不属于本源码发布内容。

对外分发包含 PrimoToon 的应用时，必须同时遵守 GPL-3.0，提供对应源码、许可证和修改说明。试渲染若未通过验收，应移除该组件及上述说明后再发布不含它的版本。
