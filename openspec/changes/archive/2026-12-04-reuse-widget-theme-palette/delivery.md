# 交付

提交消息：`perf(widgets): reuse calendar and todo system palettes`

## 实现

月历与待办的原生绘图渲染器在其现有生命周期内只读取一次 Windows 应用主题。顶层托盘接收 `WM_SETTINGCHANGE` 和 `WM_THEMECHANGED`，通知已打开的面板丢弃色板并重绘原有控件。静置或关闭后再绘制会重新读取设置。[Windows 设置通知](https://learn.microsoft.com/en-us/windows/win32/winmsg/wm-settingchange) [Windows 主题通知](https://learn.microsoft.com/en-us/windows/win32/winmsg/wm-themechanged)

## 诊断

基线 `da63fca`，Windows 11 22631，.NET SDK 11.0.100。两份诊断 Native AOT 都用 `dotnet publish src/DeskKit.App -c Release -r win-x64` 发布，探针在实际系统色板解析和两个原生绘制入口计数。基线诊断 App SHA-256 `DD2BEA31457FFE61F31267C8B1EFB4D46DC14628ABB0917FC5D8864957949E1B`，候选诊断 App SHA-256 `035E913971CBC9B2297B6734F79EDA4BCA15D23232EC5AA8D39DAFE7CB032E95`。

月历走真实托盘命令打开原生面板，按方向键选择相邻日期并验证真实焦点。待办通过 CLI 建八条隔离数据，刷新原生列表。两臂分开启动，三组交错。暖时延为六次交互的中位数，静置工作集在最后一轮绘制后 1.4 秒读取。

| 阶段 | 原生绘制次数 | 基线注册表查询 | 候选注册表查询 |
| --- | ---: | ---: | ---: |
| 月历自然打开或重开 | 43 | 43 | 1 |
| 月历静置后首次方向键 | 6 | 6 | 1 |
| 月历连续六次方向键 | 36 | 36 | 0 |
| 八行待办自然打开或重开 | 8 | 8 | 1 |
| 八行待办连续六次重绘 | 48 | 48 | 1 |

| 组 | 月历暖方向键基线 → 候选 ms | 待办重绘基线 → 候选 ms | 月历静置工作集变化 B | 待办静置工作集变化 B |
| --- | ---: | ---: | ---: | ---: |
| 1 | 8.901 → 5.627 | 4.053 → 3.472 | −172,032 | −192,512 |
| 2 | 7.491 → 5.191 | 4.125 → 4.164 | +516,096 | +61,440 |
| 3 | 5.478 → 5.164 | 3.969 → 3.559 | −229,376 | +114,688 |

方向键的计时包含读取原生选中日期、检查焦点并更新受影响的按钮。冷方向键与首次打开波动较大，第二组基线月历还在采样空档被 Windows 额外重绘 42 次。主机测试期间另有隔离功能来宾，数据支持重复查询明显减少，未据此承诺普遍的时延或内存收益。静置总工作集及私有页变化均无稳定方向。[原始交错数据](preview-paired-da63fca.jsonl)

## 原生交互

主线 `1471a7a` 上移除诊断后重新 Native AOT 发布，App 为 7,355,904 B，SHA-256 `869BF844C7A2336C448890F9DEF42C2A6826A9D6F973A8AB52850FC6C52A0135`。`calendar-redraw-accessibility.py` 验证 42 个原生按钮不重建、实际键盘焦点、MSAA 日期名及 Per-Monitor V2 DPI。

重放到 `e066fa4` 后再次发布无诊断版本，App 为 7,386,112 B，SHA-256 `96D0E281F2A0FF3C9BF2D4A5ABB4484273609A49C1B4EC27C3CEE71D1365BC90`。月历无障碍复测通过，`todo-panel.ps1` 验证 MSAA 名称、原生文本绘制、自动收展、已完成筛选和重启。主控独立运行 `dotnet test DeskKit.slnx -c Release`，55/55 通过。

最终重放基线 `2fa3373`。无诊断 Native AOT App 为 7,391,232 B，SHA-256 `AC25616BC860A4A637A1EB78B6CAFD35BDB8DAF92CCE7FBA3527F40A9ACAFCC2`。同一二进制的月历和待办原生回归均通过，`dotnet test DeskKit.slnx -c Release` 57/57 通过。

在 Windows Sandbox 的普通无参数便携宿主中，月历与待办实际嵌入格子所在桌面层。夹具只写来宾主题值并经 Windows 广播深色设置通知，再向托盘发送一次主题变更消息切回浅色。两次通知后夹具仅轮询实际窗口像素，双方从 `F7F9FC` 切至 `181A1F`，再回到 `F7F9FC`。本轮观测到 94.20 / 33.85 ms 后两个面板均完成更新。每次通知各新增一次注册表解析，重新绘制 42 个日期按钮和 8 条待办。日期 HWND、原焦点和 MSAA 日期名通过。关闭两窗后写入深色，无通知重开时两窗均显示深色。正常退出恢复 Explorer 图标和原偏好，来宾设置和夹具均隔离。[真实像素、计数与焦点](embedded-theme.json) [运行结果](embedded-status.txt)

## 复跑

将 [计数夹具](widget-theme-palette.py) 放到 `tests/smoke`，从 `da63fca` 应用 [基线探针](baseline-diagnostics.patch)，从候选提交应用 [候选探针](candidate-diagnostics.patch)，分别发布 Native AOT。运行 `python -X utf8 -B tests/smoke/widget-theme-palette.py --baseline <App> --candidate <App> --cli <CLI> --output <JSONL>`。

嵌入配对用实际候选诊断 App、Guard、SQLite DLL 与 CLI，映射至 Sandbox 的 `C:\fixture\binaries`。另映射 `C:\fixture\tests` 中的 `widget-theme-notification.py` 及同目录导入依赖、`C:\python` 中的 Python x64 和 `C:\results` 可写输出目录。用登录命令运行 [Sandbox 启动脚本](run-widget-theme-sandbox.ps1)。
