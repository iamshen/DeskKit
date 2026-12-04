## 1. 实现与验收

- [x] 1.1 用同一原生产物隔离证明 Recent 的宿主映像驻留贡献。
- [x] 1.2 实现一次性读取并验证 Recent 搜索、取消和本地历史保留。
- [x] 1.3 发布 AOT 并复跑挂载组合与隔离对照。

## 验收记录

Windows 11 22631、SDK 11.0.100，临时便携和 Recent 夹具。

- `dotnet publish src/DeskKit.App -c Release -r win-x64` 在 `eb1849f` 上通过，生成 7,184,896 字节的 DeskKit.exe。
- `python -X utf8 -B tests/smoke/quick-search.py --recent --apps --published-app <EXE>` 最终重跑通过。Windows 确认 Alt+X 注册，全部和最近类别均含系统快捷方式，最近优先与去重、过滤和原路径均通过；应用、便签、待办链路通过。测试用 `WM_HOTKEY` 打开隔离窗口。
- `python -X utf8 -B tests/smoke/recent-worker.py --app <EXE>` 通过，回执为 `worker_one_request=True native_shell_paths=True blocked_worker_cancelled=True timeout_found_local_history=True child_deadline=True`。
- `recent-residency.py --rounds 2 --app <EXE>` 在 `8381b71` 基线与同基线一次性工作进程候选测量。两轮反转次序后各条件一致。关闭后映像页增量见下表。候选引入独立子进程自身超时前测得 A/B，最终两端超时均另以原生产物复验。

| 关闭搜索后的映像页增量 | 原进程读取 | 独立进程读取 |
| --- | ---: | ---: |
| Recent 文件夹缺失 | 4,964,352 B | 4,997,120 B |
| Recent 文件夹为空 | 6,332,416 B | 5,812,224 B |
| Recent 中一个有效链接 | 9,777,152 B | 5,939,200 B |

基线单链接相对缺失增加 4,812,800 B，主要涉及 Windows Storage、COM、属性系统和 Shell。候选单链接比基线减少 3,837,952 B。原始采样见 `preview-baseline.jsonl` 和 `preview-candidate.jsonl`。

`mounted-host-performance.py --rounds 1 --settle 3 --app <EXE> --cli <CLI>` 在相同 `8381b71` A/B 桌面真实挂载。关闭搜索后宿主和守护合计 37,482,496 → 31,322,112 B，最终静置 36,704,256 → 30,498,816 B，四窗同时可见 50,339,840 → 45,588,480 B，冷启动可用 299.71 → 284.42 ms。刷新交互的采样上界全部低于 200 ms。全功能静置内存仍高于 25 MB。原始输出见 `mounted-baseline.jsonl` 和 `mounted-candidate.jsonl`。
