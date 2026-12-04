## 1. 桌面工具冲突检查

- [x] 1.1 在 Host 中识别同会话冲突，从 App 正常入口取得单实例锁并初始化路径后、挂载前检查。冲突提示具名并以 10 退出。
- [x] 1.2 执行严格规格检查、构建、测试、win-x64 Native AOT 发布及 Windows 替身冒烟。

额外实机覆盖待验证。在安装四类真实产品的 Win11 24H2+ 交互环境中逐一验证冲突，重点检查 WPS 启动器退出后及 Fences 设置窗口关闭后的持续冲突。

## 完成记录（2026-12-04）

Windows 11 企业版 23H2（10.0.22631），交互式会话，.NET SDK 11.0.100。基线 e941d43。

- 退出 0，openspec validate 2026-12-04-detect-desktop-conflicts --strict。
- 退出 0，dotnet build（0 警告、0 错误）。
- 退出 0，dotnet test --no-build（Core 7 项、Engine 1 项通过）。
- 退出 0，dotnet publish src/DeskKit.App -c Release -r win-x64（Generating native code；DeskKit.exe 2,985,472 字节）。
- 退出 0，powershell.exe -NoProfile -File tests/smoke/conflicts.ps1（9 项通过。同一会话中启动替身，断言真实提示、启动进程退出、替身仍在运行以及原生 Shell 图标可见性和 HideIcons 一致）。

~~~text
No candidates exit=0 host=4458550 icon-state=True/0
WPS ordinary document argument exit=0 host=4524086 icon-state=True/0
WPS desktop argument exit=10 host=0 icon-state=True/0
WPS desktop service exit=10 host=0 icon-state=True/0
Unrelated kdesktopservice exit=0 host=2425800 icon-state=True/0
Tencent exit=10 host=0 icon-state=True/0
Unrelated DesktopMgr exit=0 host=1900632 icon-state=True/0
Coodesker exit=10 host=0 icon-state=True/0
Stardock Fences exit=10 host=0 icon-state=True/0
~~~

### 识别依据

- WPS 的公开资料确认旧版桌面功能用 /kdesktop 启动；社区记录了 wps.exe 和 ksolaunch.exe 两种入口。实际冒烟使用 x86 替身验证完整参数与普通文档参数的区别。从 WPS 官方 CDN 的 12.1.0.16929 安装包前缀读出 NSIS 头，从文件偏移 333585 开始的 NSIS 数据记录用原始 DEFLATE 静态解出内层安装程序前缀。内层 PE 的 CompanyName 为 Zhuhai Kingsoft Office Software Co.,Ltd，FileVersion 为 12.1.0.16929；其 UTF-16 字符串包含 /kdesktop、restartDesktop、kdesktopservice.exe、kdesktopshellext64.dll。整包下载超时，未验证整包签名或单独服务映像资源。运行时将服务名与金山文件版本资源结合检查。[WPS 12.1.0.16929 官方包](https://official-package.wpscdn.cn/wps/download/WPS_Setup_16929.exe) · [WPS 学堂](https://www.wps.cn/learning/question/detail/id/335083) · [WPS 社区 wps.exe](https://bbs.wps.cn/topic/6743) · [WPS 社区 ksolaunch.exe](https://bbs.wps.cn/topic/52946)
- 腾讯原厂 CDN 安装器通过 Authenticode 检查。从其内嵌 7z 数据静态提取的 DesktopMgr.exe、DesktopMgr64.exe 均通过腾讯签名检查，文件版本 3.3.1491.127，ProductName 为桌面整理，CompanyName 为 Tencent。[腾讯安装包](https://webcdn.m.qq.com/spcmgr/download/DeskGo_3_3_1485_127_full.exe)
- 酷呆原厂 2.2.2.6 x86、x64、ARM64 安装器通过 Authenticode 检查。x86 包含 coodesker.exe，x64 和 ARM64 的文件列表均包含 coodesker-x64.exe。x86、x64 产品名为 Coodesker，ARM64 此次仅核对包内文件名。[酷呆官方发布清单](https://www.coodesker.com/coodesker-desktop/release2.json)
- Stardock 版本记录列有 Fences.exe，Fences 7.0.0.9 试用安装器通过 Stardock 签名检查。官方支持论坛记录 DesktopDock.dll、DesktopDock64.dll 为 Fences 的桌面模块，本案还检查桌面 Explorer 的已加载模块。Windows 替身冒烟覆盖 Fences.exe 路径，Explorer 模块路径仍待真实产品验证。[Stardock 版本记录](https://www.stardock.com/products/fences/history) · [Stardock 支持论坛](https://forums.stardock.com/322286/exception-after-re-opening-edit-dialog) · [Fences 7 试用下载](https://www.stardock.com/products/fences/download-trial)
