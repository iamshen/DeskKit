## 1. 桌面空白处首次右键显示桌匣

- [x] 1.1 先以签名包验证 DesktopBackground 的宿主进程、层级、子菜单、注册及回滚，失败保留未通过。
- [x] 1.2 在 Windows 沙盒实测默认菜单、经典菜单、命令路由、禁用、升级和卸载。
- [x] 1.3 运行 dotnet build -c Release、win-x64 Native AOT 发布及适用冒烟，记录输出和未覆盖项。

## 完成记录

- 2026-12-21：隔离原型已编译和打包，见 [prototype](prototype/README.md)。MSVC x64 /W4 /WX 无警告，MakeAppx SDK 10.0.26100.0 生成外部位置包成功。原型来宾 PowerShell 语法解析无错误；`openspec validate 2026-12-21-integrate-desktop-primary-menu --strict` 通过。
- CurrentUser\My 与 LocalMachine\My 均未发现代码签名证书，当前 MSI 打包及 CI 没有签名流程。生产部署条件尚未满足。经典级联暂时保留。
- 实际签名包加载、第一层默认菜单、命令与宿主进程、禁用、升级、卸载，以及 24H2+ 与正式 AOT 产品交付证据仍待核验。

- 2026-12-21：隔离来宾 Windows 10.0.22621.0，MSIX 临时自签证书签名成功并注册，截图 `DeskKitMenu-20261221173219/results/primary-menu.png` 可见默认菜单首层桌匣；`DeskKitInspect-20261221174058/screen2.png` 实际展开 10 个子命令，模块采样位于 dllhost。原型自动定位有失败，人工坐标点击便签虽启动宿主但首次记录未证明便签窗口或数据；保留待核验。包移除首次超过 15 秒，探针调整为 120 秒并计时。
- 已改现有动作清单、分组、Recent 预选和月历。私有蜂巢 AOT 冒烟输出：Application hive only: enabled, updated, removed 10 verbs; preserved sibling and unowned entries. 覆盖初次注册、旧 8 动词顺序迁移、禁用和其他副本保护。旧 EXE 搭配新 WiX 的 UTF16LE 入口保护已实测拒绝。
- App/CLI 独立 Native AOT 前一轮发布、WiX 1.0.22/1.0.23 打包均退出 0。最终签名身份可选部署通路 App Release build 0 警告 0 错误、App Native AOT 通过；生产 DLL MSVC /W4 /WX 与 MakeAppx x64 编译通过。已提供仅在沙盒签名和证书信任的双阶段验证，但正式签名密钥缺失且产品完整生命周期仍须实测。
- 双阶段签名脚本在来宾实际创建临时证书、签名并 SignTool verify /pa 校验 1.0.22.0 和 1.0.23.0 MSIX 均成功；宿主仅接收公钥 CER 与两个签名包，未导入证书。签名产物实际通过 package-installer.py 的签名头、DesktopBackground 唯一作用域、x64 DLL CLSID/启用合同与资源暂存检查。签名测试 MSI 的行政解包冒烟 PASS（基础载荷、额外身份组件、签名、安装表、CLI 与 SQLite）。
- Native Invoke 命令构造独立测试：`argc=3 command="C:\Users\Test User\DeskKit.exe" --desktop-menu-action new-note`。私有蜂巢新用例确认 ModernEnabled 与 LegacyDisable 防重复、回落经典、历史 8 动词迁移均通过。
- 生产签名 MSI 首轮 17:52:02：安装 3.97s 退出 0，身份 1.0.22.0，现代默认菜单 10 项、经典菜单仅一个桌匣；模块采样仅 dllhost:6756。点击新建便签得到真实进程参数和 CLI 持久化数据。设置禁用后外部注册仍存在，未通过完整生命周期。
- 17:59:55 修订轮：带 DeskKit 专属虚拟化排除的签名包安装和默认/经典菜单仍通过。父进程从代理启动后 GetPackageFullName 确为 DeskKit.PrimaryMenu，便签 HWND 可见标志为 true、物理矩形 (80,80,400,320)，但中心 WindowFromPoint 不属于便签、屏幕 RGB #9ABCD5，PrintWindow RGB #000000。已单独交桌面/组件案排查遮挡；菜单动作数据已证实。设置探针遇对话框先于控件创建的竞态，现按托盘 PID、对话框类/名称及两个可见子控件联合等待。禁用及升级卸载新方案仍待再次进入真实来宾。
- 关闭身份包集成现同步设置 ModernEnabled=0 并保留 LegacyDisable 即可立即隐藏两类菜单，MSI 升级保持此状态并更新包版本；MSI 卸载再执行最长 120s 的 Remove-AppxPackage。私有蜂巢 AOT 验证禁用、刷新保留、重新开启、经典回退通过。

- 18:03:17 首轮签名部署生命周期：Windows Sandbox 22621，1.0.22.0 安装 3.97s 退出0，实际首层和子菜单见 identity-default-menu.png、identity-submenu.png，经典菜单仅一个桌匣见 identity-classic-menu.png；模块采样仅 dllhost:6644。关闭设置 0.322s、ModernEnabled=0+LegacyDisable，identity-disabled-default-menu.png 实际无桌匣；签名升级 3.627s 到 1.0.23.0 仍不显示；重新开启设置 0.326s；卸载 2.30s，包、注册组、所有权标记和值、DLL、MSIX及程序全部移除。移除临时信任后再次装同签名 MSI 6.78s 退出0，经典回落、包无注册；卸载 0.739s 退出0，无残留。原始结果目录为 DeskKitOffline-20261221180317/results，保留各 MSI 日志，原始生命周期记录和截图已复制至 [evidence](evidence/)，见 [SHA256](evidence/sha256.txt)。
- 菜单物理点击得到正确 new-note 参数与一条持久化便签，本轮 DeskKit.Note HWND=327728、矩形80,80,400,320、中心命中属于 Note。屏幕中心仍为壁纸 #9ABCD5、PrintWindow #000000，实际可见像素未通过。与菜单声明式注册和路由分开记录，交桌面组件层级排查，24H2+ 未覆盖。
- 18:09:10 复验 [完整来宾记录](evidence/180910/identity-lifecycle.txt)。主程序换父后重建分层面，[新建便签实际屏幕](evidence/180910/identity-note-click.png) 中心像素 #FAF8EA，命中与数据库回读均通过。分别从开启和关闭状态升级、无信任回退、卸载与清理通过。来宾仅有 22621，正式签名及 24H2+ 未验。
- 18:27:28 基于 1bf5421 独立构建，Release 0 警告 0 错误，App 与 CLI win-x64 Native AOT 便携包 f9517dcbfc7b3798d21dc2243d9a0e8916f6ce932e22eab4356bf3ae90b7d5f1，临时信任的签名身份包与 MSI 联合验收。默认右键、展开、冷启动命令、便签实际像素、开关双状态升级、卸载和未信任回退通过，[原始记录](evidence/182728-lifecycle.txt)。主机 22631，来宾 22621，不覆盖 24H2+。
- 18:48 无 Version 环境变量，独立分支从源码运行 package-installer.py --version 1.0.22 后 WiX msi decompile -x 解包，App 文件版本 1.0.22.0。签名身份包 1.0.22、1.0.23 分别与同版 MSI 匹配通过，改传 1.0.21 均抛出版本不匹配错误。此检查不代替目标机的签名信任验证。
- 20:27:40 在 a66472c 加本案的四页设置上复验。来宾 22621.3296，禁网、禁剪贴板，夹具内临时信任。对照图 2、3，[首次右键](evidence/202740/identity-default-menu.png)、[十项子菜单](evidence/202740/identity-submenu.png)、[冷启动便签](evidence/202740/identity-note-click.png)、[经典菜单](evidence/202740/identity-classic-menu.png)、[禁用后](evidence/202740/identity-disabled-default-menu.png)。[生命周期](evidence/202740/identity-lifecycle.txt)中开启与关闭分别升级、卸载和不信任回退共八次 MSI 均退出 0。启动器退出 0，两进程归零。测试 MSI SHA256 为 d14e4db5f60c0a61cdcfd2021f76fcae9c1829ca610704469af7d44741eb0904 和 9164c66aa5b461b1b918b683c0a997f25516add4074d8c42f4d475c39436ed98。仅验证来宾，24H2+ 仍缺，未合并。

- 最终验收按用户明确的 Windows 沙盒范围执行，不按系统版本设置合并条件。复查图 2、3 与 202740 证据，命令加载于 dllhost，禁用、两种升级状态、卸载、无信任回退通过。desktop-menu --registry-only 隔离 hive 复测 10 项命令增改删及其他注册保留通过。测试签名仅供沙盒。
