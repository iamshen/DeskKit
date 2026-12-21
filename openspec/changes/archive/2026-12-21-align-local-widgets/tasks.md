## 1. 本地日历、便签与待办联动

- [x] 1.1 先核对本地数据模型与组件样式，再测试周月跨年、节气、提醒及折叠。
- [x] 1.2 复测图片读写、回收、重复待办、离线同步和四窗内存。
- [x] 1.3 运行 dotnet build -c Release、win-x64 Native AOT 发布及适用冒烟，记录输出和未覆盖项。

## 完成记录

实施与隔离探针记录（2026-12-21）。

- `dotnet build src/DeskKit.App -c Release --artifacts-path publish/widgets-build`（绝对展开路径）退出 0，0 警告 0 错误。`dotnet publish src/DeskKit.Cli -c Release -r win-x64 --artifacts-path ...` 退出 0。独立 App `--artifacts-path` 编译和 ILC 成功、产生真实 Native AOT 主程序，最后的既有 `PublishIconWatchdog` 目标重复拼接绝对路径（MSVC C1083、MSB3073），不能计为完整包发布通过。主控使用仓库常规路径正式发布。
- `tests/smoke/calendar-views.py --app <独立 AOT App> --cli <独立 AOT CLI>` 退出 0。验证同一跨年记录在周、月、日程中一致，日期连续、折叠尺寸、本地便签/搜索入口、五个实际原生菜单色样和选中态、薰衣草紫兼容及全部便签选择器。
- `tests/smoke/calendar-desktop-style.py --app <独立 AOT App> --png <窗口图>` 退出 0，验证 308×384 初始周窗、月窗高 564、时钟、无 caption、layered style、非空 PrintWindow 像素及关闭。真实壁纸合成与物理输入仍由主控沙盒检查。
- 候选隔离预览回归：calendar-panel、calendar-redraw-accessibility、calendar-upcoming、note-recycle、note-defaults、note-preview、widget-sync-live 均有退出 0 的实测。首次 note-preview 发现正文预览旧 ID 308 与新按钮冲突，改新按钮为 309、保留旧 ID，复测 DirectWrite 正文、图片和原生可访问性通过。正常宿主 note-preview-checklist 在宿主另一 DeskKit 在途期间未完成，保留待验。
- 原生菜单无格子冷启动时的来宾证据显示便签 HWND 可见但位于 DefView 后方，中心命中 Explorer。已纠正有限组件矩形的 Z 序，更新 `tests/smoke/calendar_window.py` 及 desktop-mount 规格。待复验 native 图标仍可见、实际中心点击、组件外图标/其他应用输入、Win+D 往返、冷启动、宿主加守护四窗驻留≤25 MB、正式 AOT 包与提醒时序。未完成项保留未勾选。
- 分层日历每次成功提交后立即释放 D2D target，绘图工厂随现有 1 秒空闲定时器释放。同源独立预览在第 1、2、6 秒分别为 27,623,424、14,868,480、14,761,984 B；托盘空闲后开旧诊断月历和新周历的第 5 秒增量分别为 8,105,984、6,225,920 B。父窗 `WM_PAINT` 需要重排以保证首次合成像素，删除该重排的试验出现黑帧并已撤回；保留即时 target 释放后复测通过。上述均为独立预览，不能替代正式四窗静置指标。
- 22621 来宾 180317 空格便签中心已命中自身但屏幕仍是壁纸（#9ABCD5），PrintWindow 中心为 #000000。把 WS_EX_LAYERED/LWA_ALPHA 建立移到真正换父后并同步首绘，来宾 180910 冷菜单入口复测中心命中自身，screenRGB=#FAF8EA、PrintWindowRGB=#F2EEDF，warmYellowBodyPixel=True，便签行已保存。180418 有格子四窗截图同样实际可见。原生图标外部输入和 Win+D、四窗驻留门槛仍以主控复验为准。
- 18:33:09 联合 AOT 便携包 ebf9c4db，来宾 22621 无网；[周月与日程、原生便签、待办和月历层级及重启](widget-results.txt)、[两轮显示桌面和显示通知恢复](display.txt) 退出 0。[周视图](calendar.png)。便签重启等待窗口可见且恰一张恢复置顶，避免 ShowWindow 首绘早于置顶。四窗静置仍超限。
- [扩展测试](extended-run.txt) 18:38:24，730 天节气和日历检查、跨年、提醒、重复待办、回收和实时同步通过，原图与 Markdown 导出检查失败。保存对话框直接 WM_SETTEXT 可读回但没有写入预期文件。改为等待预填文件名、聚焦并 EM_REPLACESEL 模拟编辑，[两项复验](exports.txt) 退出 0，导出图与源文件字节相同，Markdown 链接可用。未更改产品导出逻辑。
- 18:53:38 ZIP 4cb3f78f。对照图 22 的时钟和周视图，独立分钟重绘后立即释放绘图资源。两版回调后的时间正确，同分钟刷新前后全屏截图 SHA-256 一致，未驻留 d3d10warp.dll。[回调记录](clock-refresh.json) · [联合性能](evidence/frame-performance.json)。四窗内存仍超限。
- 19:12:04 [联合包 67362352](evidence/ordered-performance.json) 升级四组达标，两种版本首次操作和便携重启仍超限。
- 19:25:10 [联合包 b6edc3a6](evidence/tiered-performance.json) 升级四组达标，新装两组及安装版重启超限。
- 19:34:03 [联合包 4a949b2c](evidence/reclaim-performance.json)，重启与升级共六组通过，首次操作仍差 600,000–632,768 B。
- 19:47:26 [联合包 53e1b4aa](evidence/cluster-performance.json) 六组通过，两种新装首次操作后仍超限 133,056–247,744 B。
- 20:01:47 [联合包 f288b956](evidence/shared-performance.json) 六组通过，两种新装首次操作后仍超限。

## 独立交付复核

- main 1bf5421 上独立构建 1.0.22，保留五页原设置，不包含一级菜单。Release 0 警告 0 错误，Core 63/63，fence-icon-lru 两组 PASS，OpenSpec 110/110。win-x64 Native AOT ZIP SHA256 c9156e6fe306befb0b1a9762df4985a3953a3d11eb380527aeb7d2d0447c20ff，MSI 84c2f68d53aa0fbc19b48a5a17d498678f1ff887236b100e193691492280d24b。
- [首轮](evidence/first.txt)图片、Markdown、回收、重复待办、实时同步、跨年及节气通过。待办固定显示器未达预期，提醒探针误用了四页设置入口。[按五页复验](evidence/second.txt)提示音、待办固定通过，月历取消日程未关闭。探针等待显示器列表初始化并回读选择，等编辑器可见且取消按钮存在后再点击。
- 对照 WPS 图 22–29 和 33，[实际桌面](evidence/widgets-desktop.png)为透底周历、时钟、日程、快捷栏与可直接输入的浅黄便签。待办沿用原生列表。单屏验证断连回退，无真多屏热拔插实测。
- [两面板最终复验](evidence/panels.txt)退出 0，[显示桌面](evidence/display.txt)恢复通过。用[五页入口](evidence/verify-five-pages.py)驱动 22621 无网来宾，[八组](evidence/performance-summary.json)新装、重启、升级正常退出及强杀均通过，最高 24,510,464 B、312.67 ms，四次升级像素通过，启动器退出 0，客户端归零。
