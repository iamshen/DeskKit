# 交付

提交消息 `perf(settings): create native page controls on first visit`。

## 原生交互

.NET SDK 11.0.100，Windows 11 22631。基线 `5565262` 与候选均用 `dotnet publish src/DeskKit.App -c Release -r win-x64` 发布，退出 0。候选 `dotnet build DeskKit.slnx -c Release -v minimal` 为 0 警告、0 错误，`dotnet test DeskKit.slnx -c Release -v minimal` 通过 57 项。基线运行原 `settings-navigation.py` 通过。候选运行以下发布版冒烟均通过，退出 0。

- `settings-navigation.py` 验证未访问时 HWND 缺席、原生列表方向键、每页 Tab 起点、MSAA 类别及便签下拉名称、草稿、保存未访问数据、取消和关闭重开。
- `calendar-settings.py` 验证农历与假日显示、取消、月历即时刷新和重启。
- `fence-opacity-settings.py` 验证滑块 0/37/100、相邻控件、现有格绘制和重启，也覆盖配色、圆角、字体、标题和图标外观。
- `index-settings.py` 与 `everything-settings.py` 验证索引项生效和清空、Everything 切换、取消与重启。

## 设置预览性能

`--preview-quick-search` 使用临时数据，交替运行六对，每对拆分常规查看与浏览全页两种新进程路径。采样从托盘打开命令到常规页可见且窗口线程响应，切页从原生列表方向键到内容可见。私有驻留取 `QueryWorkingSet` 的私有页，按每次打开前读数对齐。设置切页后等 250 ms，关闭后等 550 ms。

| 观察项 | 基线 | 候选 |
| --- | ---: | ---: |
| 常规页原生子窗口数 | 69 | 17 |
| 首次依序打开常规、外观、规则、轻办公、搜索后的子窗口数 | 69 / 69 / 69 / 69 / 69 | 17 / 38 / 49 / 62 / 69 |
| 常规路径首开，中位数及范围 | 49.03 ms（47.93–61.44） | 22.46 ms（22.09–25.98） |
| 常规路径私有驻留增量，中位数及范围 | 620 KiB（596–628） | 438 KiB（424–464） |
| 全页路径首次切外观，中位数及范围 | 9.52 ms（8.76–12.07） | 25.31 ms（24.33–26.55） |
| 全页路径结束后私有驻留增量，中位数及范围 | 776 KiB（768–800） | 786 KiB（772–800） |

常规路径六对私有驻留均少 152–204 KiB，关闭后 550 ms 同样。全页路径结束及关闭后六对私有驻留变化在 −20 至 +32 KiB 间。每页可见直接子控件的 ID、顺序、窗口矩形全部一致。

## 实际 MSI

WiX 4.0.6 与 .NET SDK 11.0.100 分别打包 1.0.6 MSI，Windows Sandbox 22621 来宾两对正反序安装。每次安装用标准用户数据路径启动两次应用，分别浏览常规页和全部页面。每轮均确认映射格、便签、待办和月历，以及 Explorer 隐藏原生图标。实际安装窗的常规页子窗口为 75→19，全页依次为 19/40/51/64/75。两种路径内可见控件的 ID、顺序和窗口矩形都匹配。八次正常退出均恢复 Explorer 图标及显示偏好，四次 MSI 安装和卸载均退出 0。

| 观察项 | 基线 | 候选 |
| --- | ---: | ---: |
| 两种路径首开范围 | 53.19–60.82 ms | 19.63–21.04 ms |
| 首次切到外观页 | 10.84 / 11.22 ms | 29.85 / 28.63 ms |
| 首次依次浏览五页累计 | 83.91 / 84.90 ms | 88.39 / 86.29 ms |
| 仅常规页打开时私有驻留增量 | 256 / 104 KiB | 84 / 64 KiB |

宿主在样本过程中有资源回收，装机的全页路径结束和关闭后的驻留差异不稳定。收益归于常规页首次打开和原生子窗口数量。首次外观切换多约 17–19 ms，依次浏览五页累计多约 1–5 ms。常规首开加快约 33–40 ms。采用首次访问时创建控件的实现。该实验覆盖 Windows 22631 与 Sandbox 22621。Win11 24H2+ 和跨屏 DPI 仍待实机覆盖。

MSI 基线 SHA-256 为 `5417614039FBE0982F1CDF527737EF47F1808452700F2892E2CFC79DCCBAF882`，候选为 `687703C11F3314C4BBA2CBD32CA0ECCCE6C796A6639879958F3F9756EDAF1B0C`。安装后的 App 哈希随两组装机样本保存。

## 复跑

从代码所在工作树设置 `PYTHONPATH` 到 `tests/smoke`，用 `python -X utf8 -B <compare_settings_pages.py> <基线 DeskKit.exe> <候选 DeskKit.exe> --pairs 6 --output <新 JSON>` 比较隔离预览。通过标准包脚本 `python -X utf8 -B scripts/package-installer.py --version 1.0.6 --wix <wix.exe> --output <MSI>` 打包两份。来宾映射两份 MSI 为 `C:\fixture\baseline.msi`、`C:\fixture\candidate.msi`，把 `compare_settings_installed.py`、`compare_settings_pages.py` 和 `tests/smoke` 的探针依赖置于 `C:\fixture\tests`，映射 x64 Python 到 `C:\python`，输出到 `C:\results`，登录运行 [来宾脚本](run-settings-page-sandbox.ps1)。

[预览与装机的计时、窗口数量和工作集](measurements.jsonl)
