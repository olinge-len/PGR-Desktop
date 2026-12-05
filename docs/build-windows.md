# Windows 构建与打包

使用 Unity 2022.3.52f1c1 构建 Windows x64 Player，参考[仓库首页](../README.md)的命令。成功后，`artifacts/win64/build-info.json` 会记录构建版本与目标平台。

制作安装包需要 PowerShell 7、WiX 6 和同版本的 `WixToolset.UI.wixext`。在仓库根目录执行：

```powershell
pwsh -File .\tools\PGRDesktop\release\Package-Preview.ps1 `
    -CompilerPath 'D:\tools\wix\wix.exe' `
    -UiExtensionPath 'D:\tools\wix-ui\wixext6\WixToolset.UI.wixext.dll'
```

`artifacts/release/0.1.0-preview/` 将生成 `PGR_Desktop_Community.msi` 和 `SHA256SUMS.txt`。首次安装时可在向导中选择路径。后续安装沿用之前的安装路径和独立的用户数据目录。
