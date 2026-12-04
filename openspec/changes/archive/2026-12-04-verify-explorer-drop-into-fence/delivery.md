test(shell): 验证 Explorer 文件拖入实际映射格

Windows 11 Sandbox 来宾 22H2 22621.3296，App 和 CLI 从 `5ae3197` 发布，`DeskKit.exe` SHA-256 为 `6894E87399CF48EE070E8C3837539D36CCA45BB0B3F9E0E712F02B6FD714DDCE`。产品正常便携启动，映射格挂载于来宾 Explorer 的 Progman。先用来宾鼠标双击进入映射子目录，再从原生 Explorer 文件窗口 `CabinetWClass` 拖放。

- Ctrl 复制 Unicode 名称文件后，源文件和子目录中的目标文件 SHA-256 相同。
- Shift 移动后，原文件从源目录消失，目标文件 SHA-256 等于移动前的源文件。
- 同名复制打开 Windows 原生 `OperationStatusWindow`，标题为“替换或跳过文件”。来宾按 Escape 后，源和目标各自保留原始且不同的 SHA-256。
- 在映射格上方、释放前按 Escape，源文件哈希不变，未创建目标文件。最终子目录有三份预期文件，映射根无额外文件，布局 SHA-256 不变。

复跑使用 `tests/smoke/explorer-fence-drop-sandbox.ps1`。Windows Sandbox 关闭网络及剪贴板重定向，把脚本 `run.ps1` 和含 App、守护、CLI、本机 SQLite DLL 及 `portable.flag` 的 `product.zip` 放入只读 `C:\fixture`，另将新空目录映射到 `C:\results`。登录命令为 `powershell -STA -WindowStyle Hidden -NoProfile -ExecutionPolicy Bypass -File C:\fixture\run.ps1`。来宾操作系统产生鼠标和键盘输入，UI Automation 仅解析源文件坐标。宿主输入、文件及设置未参与。

来宾回执 `PASS guest Explorer pointer drops into current mapped subdirectory; copy, move, conflict and cancel; exit=0`。App 与 CLI 双 Native AOT 通过。已发布的 `OleFileData.exe --drop-target` 验证真实 OLE 注册和撤销、子目录复制、根目录移动、取消及目标失效，退出码 0。此案未改动产品代码。Windows 11 24H2+、跨卷移动和实体多显示器仍未覆盖。
