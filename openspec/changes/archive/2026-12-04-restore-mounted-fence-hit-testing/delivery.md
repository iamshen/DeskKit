fix(host): 恢复桌面部件的真实鼠标命中

修复前用实际 Explorer 挂载的 Windows Sandbox 22H2 22621.3296、Edge 158.0.4370.45 复现。原生列表的可见性为 False、HideIcons 为 True，格子可见且紧邻在 SHELLDLL_DefView 后。来宾原生鼠标拖放后页面仍为 ready；诊断仅移动格子自有 HWND 到 DefView 之前，命中转为 DeskKit.DesktopFence，同一真实输入路径收到文件。诊断顺序变更仅用于证实根因。

修复版在 `ab88172` 和 `96333ec` 两个发布基线全组通过。最后一轮 `DeskKit.exe` SHA-256 为 `A088C1BCAB82C8203D222CED9E4F727930CDD0C9890DEB4AEA335B5D285C508A`。用 `tests/smoke/browser-file-drop-sandbox.ps1` 复跑。网络和剪贴板重定向关闭；只读 `C:\fixture` 内放脚本 `run.ps1` 和 `product.zip`，将空目录映射至 `C:\results`。产品 ZIP 含发布版的 App、恢复守护、CLI、本机 SQLite DLL 和 `portable.flag`。来宾启动命令为 `powershell -STA -WindowStyle Hidden -NoProfile -ExecutionPolicy Bypass -File C:\fixture\run.ps1`。

```text
fence root class=Progman owner=explorer
desktop note hits Edit at 520,244
desktop todo hits Edit at 242,497
desktop calendar hits Button at 740,612
transparent desktop point hits SHELLDLL_DefView
foreground Edge covers fence; Win+D reveals all four desktop windows and toggles back
guest pointer hit from=DeskKit.DesktopFence (86,158) to=Chrome_RenderWidgetHostHWND (1504,500)
DeskKit browser probe PASS trusted drop fixture-测试.txt 000102204180ff0d0a424300
guest native list shown; all four windows return behind DefView
PASS source and layout SHA-256 unchanged; Explorer icon visibility=True HideIcons=False restored; normal exit=0
PASS force-kill restores native list visibility and preference
```

`dotnet build -c Release --nologo`、`dotnet test -c Release --no-build --nologo` 和 App/CLI 的 win-x64 Native AOT 发布均通过，49 项测试通过。实测覆盖 Progman 下的透明空白与受接管四窗。WorkerW 是相同探测逻辑支持的备用 Explorer 父窗口，此轮未出现；Win11 24H2+ 和多屏未实测。宿主物理输入、文件、剪贴板和图标偏好没有参与。
