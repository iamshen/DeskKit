## Commit

- `perf(core): 避免便携启动加载配置目录依赖`

## Evidence

Windows 11 22631 x64、单屏 96 DPI、.NET SDK 11.0.100。基线 `ed5356b`，候选仅修改存储解析。真实 App Native AOT，复用正式 `mounted-host-performance.py` 的正常宿主、12 文件映射格、恢复的便签和独立守护；在首次可用之后静置 5 秒取原始工作集。每次使用独立便携夹具并正常退出。

| 组 | 基线静置 | 候选静置 | 减少 | 候选首次可用 |
| --- | ---: | ---: | ---: | ---: |
| 1 | 28,950,528 B | 27,463,680 B | 1,486,848 B | 331.85 ms |
| 2 | 28,917,760 B | 27,553,792 B | 1,363,968 B | 379.22 ms |
| 3 | 28,962,816 B | 27,414,528 B | 1,548,288 B | 291.21 ms |

首次静置工作集页归因中，三轮基线均可见 Windows Storage 708,608 B 和 Shell32 442,368 B，三轮候选未出现在映像页。便携首次静置仍超 25 MB；M2 的独立映射格入口原本绕过存储解析，另保留其原口径。

`dotnet test tests/DeskKit.Core.Tests -c Release --filter FullyQualifiedName~PathResolverTests` 的 6 个用例通过，包括带同名目录的常规模式、便携保留现有布局、目录不可写和缺失的常规配置路径。
