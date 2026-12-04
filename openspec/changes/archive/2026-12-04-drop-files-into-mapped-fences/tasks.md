## 1. 已验收

- [x] 1.1 接入真实映射格、导航路径与标准 OLE 生命周期。
- [x] 1.2 用临时文件实测 Windows Shell 复制、移动、取消、注册和解绑。
- [x] 1.3 构建、AOT、格子回归、同口径工作集与严格规格。

## 2. 实测

Windows 11 x64 22631、96 DPI、.NET SDK 11.0.100，集成基线 `b07f5d2`。`dotnet build` 0 警告和 0 错误，`dotnet test --no-build` 通过 41 项。App 与 `tests/smoke/ole-file-data` 的 `dotnet publish -c Release -r win-x64` 均退出 0，主程序 5,844,480 B。

- `OleFileData.exe --drop-target` 通过原生 COM 虚表调用生产代理。Shell 的 Ctrl 复制到当前映射子目录，Shift 移动到映射根目录。验证两边文件内容、取消、目标变更后拒绝旧落点、收起后拒绝以及窗口解绑重绑。Shell 优化移动实测 HRESULT 0、效果 0，临时文件在源端消失并出现在当前目录。[Windows Shell 优化移动语义](https://learn.microsoft.com/en-us/windows/win32/shell/datascenarios)
- `fence-mapping.ps1` 读实际发布包的两个格子 HWND，只有映射格具有实际 Windows OLE 目标，隐藏解绑、显示恢复、隐藏时重建、进入子级、返回及解除映射通过。`fence-render.ps1 -RequireHardware` 四种样式及真实原生图标均通过。
- 原有 `OleFileData.exe` 拖出回归仍返回取消 `0x40101`、效果 0，独立进程读到 `CF_HDROP=1` 和完整 Unicode 临时路径。
- `fence-refresh.py --cold-rounds 2 --warm-rounds 3` 退出 0。新增名称/删除的外部像素观测上界 188.0/189.3 ms，图标最迟提交 189.0 ms，图标外部像素观测上界 223.1 ms。瞬时新增后删除在 108.7 ms 并为空帧。

## 3. 旧口径的合计驻留回归

继续使用 M2 原始 [组合脚本](../2026-12-04-reduce-m2-resident-memory/measure-preview-and-guard.ps1)。相同 12 文件真实映射格、托盘、目录监听与守护进程，静置 5 秒后只累加原始 `WorkingSet64`。

| 轮次 | 启用拖入前 | 启用拖入后 | 增加 |
| --- | ---: | ---: | ---: |
| 1 | 19,808,256 B | 22,081,536 B | 2,273,280 B |
| 2 | 19,931,136 B | 21,950,464 B | 2,019,328 B |
| 3 | 19,922,944 B | 21,954,560 B | 2,031,616 B |

保留 `RegisterDragDrop` 的真实功能产物超出 20,000,000 B 目标约 1.95–2.08 MB。定位时仅省略注册调用的对照为 20,316,160 B；同阶段功能产物为 21,979,136 B，主要增加在 `combase.dll`、`twinapi.appcore.dll`、`clbcatq.dll` 与 `dataexchange.dll`。目标文件夹的 Shell 对象等到拖动进入才初始化。组合数据仍为独立预览和真实守护，完整 Explorer 接管须在独立桌面复验。

- [ ] 恢复原口径的 20 MB 合计预算，保留标准 Windows OLE 注册。
- [x] Windows Sandbox 22H2 从实际 Explorer 用真实来宾鼠标拖入正常宿主的映射格，验证复制、移动、同名冲突及取消。见[来宾物理拖放](../2026-12-04-verify-explorer-drop-into-fence/tasks.md)。
