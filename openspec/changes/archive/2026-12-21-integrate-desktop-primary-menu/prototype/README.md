# 一级菜单隔离原型

本原型用于验证声明式 DesktopBackground 扩展。MSIX 仅包含标识清单，DLL、程序、图标资源位于 MSI 的外部安装目录。实现通过系统 COM 代理创建命令及枚举子命令，动作沿用现有 `--desktop-menu-action` 路径。在 `DllGetClassObject` 中拒绝非 dllhost.exe 进程的实例化。

## 构建

使用 Visual Studio x64 C++ 工具链和 Windows SDK BuildTools 的 x64 二进制目录。

```powershell
pwsh -NoProfile -File prototype/build-probe.ps1 -SdkBin <Windows SDK x64 bin> -Output <新的空目录>
```

2026-12-21 已以 SDK 10.0.26100.0 实测构建。/W4 /WX 编译及 MakeAppx 退出码为 0。脚本输出的 MSIX 未签名，使用 /nv 创建外部位置标识包。

## 只在隔离来宾验收

把构建输出的 DLL、MSIX、资源目录 Assets、signtool.exe、run-probe.ps1 和正式 DeskKit-x64.msi 一起以只读方式映射至 C:\fixture。结果写入独立的 C:\results。主控按仓库的单沙盒启动规则执行：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File C:\fixture\run-probe.ps1
```

脚本只接受 WDAGUtilityAccount，自签并信任仅存于来宾的测试证书，安装外部位置标识包，等待并点击实际桌面默认菜单，记录截图、模块所在进程、命令启动结果与包卸载结果。最终清除临时测试证书并关闭来宾。合并同一来宾验收时，主控可传入 -KeepGuest 并负责外围 finally 关闭。

正式发布签名条件仍缺失。主机 CurrentUser\My 与 LocalMachine\My 未发现代码签名证书，现有 MSI 构建脚本及 CI 没有签名流程。自签测试证书及信任步骤仅用于此隔离验证，未纳入安装包、产品注册及用户系统，也未变更现行经典菜单。

参考：
- [DesktopBackground 的清单声明](https://learn.microsoft.com/en-us/uwp/schemas/appxpackage/uapmanifestschema/element-desktop10-itemtype)
- [IExplorerCommand 与应用标识](https://learn.microsoft.com/en-us/windows/apps/desktop/modernize/integrate-packaged-app-with-file-explorer)
- [外部位置标识包](https://learn.microsoft.com/en-us/windows/apps/desktop/modernize/grant-identity-to-nonpackaged-apps)
## 正式部署通路

生产 DLL 与清单位于 `src/DeskKit.Shell/ContextMenu/Native/`，由下列脚本生成待外部签名的标识包。发布机构提供自己的稳定 Publisher、版本与三张应用图标资源。签名所需证书由发布机构管理并符合目标机器原有信任。

```powershell
pwsh -NoProfile -File scripts/build-primary-menu.ps1 -SdkBin <SDK x64 bin> -Output <新目录> -Version <MSIX 四段版本> -Publisher <证书 Subject> -Assets <图标目录>
python scripts/package-installer.py --version <MSI 三段版本> --portable <本次生成 ZIP> --identity-msix <已签名 MSIX> --identity-dll <匹配 DLL> --identity-assets <匹配图标目录> --output <MSI>
```

未传入三项标识输入时 MSI 沿用经典菜单。携带标识包且目标用户已信任其签名时，安装提交阶段尝试注册外部位置包。用户正常开关仅更新自有菜单状态，禁用时 ModernEnabled=0 并保留 LegacyDisable，使两类菜单均隐藏，重新启用即时恢复。标识包的注册、版本更新和移除由 MSI 生命周期处理，避免开关同步等待系统 COM 代理清退。注册失败回落经典级联。便携包不包含标识组件。

隔离验证以 `sign-identity-in-sandbox.ps1` 只在第一来宾内签名，输出签名 MSIX、CER 公钥和验证记录；下一来宾以 `run-signed-identity-sandbox.ps1` 在临时信任下安装、操作设置、升级及卸载。主机只负责打包，不导入临时证书。
