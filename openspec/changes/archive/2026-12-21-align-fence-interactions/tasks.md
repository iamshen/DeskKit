## 1. 格子分类、工具栏与映射交互

- [x] 1.1 按图 11–15、57 验证菜单、焦点、重命名、解散与排序，验证文件清单不变。
- [x] 1.2 验证真实 Explorer 拖入拖出、映射目录监听、离线回退和恢复。
- [x] 1.3 运行 dotnet build -c Release、win-x64 Native AOT 发布及适用冒烟，记录输出和未覆盖项。

## 完成记录

- 实际标准桌面格的分类通过现有默认文件类型匹配，保留自定义规则、映射标签与格子文件源；筛选在已读目录快照上执行。工具栏显示折叠、锁定、视图、更多及映射搜索，原生 BUTTON 保留键盘操作及 MSAA 名称。选中分类有下划线；列表按当前排序显示修改时间，相邻同日期共享日期。筛选后手动换序只替换对应全量路径位置。
- `python -X utf8 -B tests/smoke/fence-filter-actions.py <DeskKit.exe>` 退出 0。隔离两格，原生分类按钮和四种不同文件名像素，实际临时 CMD 活动，列表视图重建后键盘原生文件菜单，时间戳实际修改后像素刷新，折叠/展开/锁定保持筛选，格内空白菜单，映射搜索取消、接受、留空清除、子目录进入/返回及筛选中真实目录重命名全部通过。
- `fence-header-actions.py --app <DeskKit.exe>`，退出 0，96 DPI，五个标题按钮 MSAA、悬停淡入与淡出、键盘 Tab 顺序、原生设置菜单及折叠重启展开通过。
- 隔离 `fence-organization.py` 自动及手动规则两组 6 格稳定；`fence-grid-spacing.py` 三种网格间距；`fence-manual-sort.py` 原生手动网格/列表排序、滚动、Esc、OLE 交接、目录级顺序与重启；`fence-offline-commands.py --app <DeskKit.exe>` 离线屏目标、相同几何与重启；`fence-rename.py`、`fence-dissolve.py` 重命名空值拒绝/取消/同 ID/重启与解散保留实际文件，均退出 0。
- `dotnet test tests/DeskKit.Core.Tests -c Release --artifacts-path ...` 63/63，新增首次桌面格持久化稳定 ID 和视图，避免首次操作使选择状态丢失。
- 最新独立 ILC 生成的 App 执行 `fence-refresh.py <DeskKit.exe> --cold-rounds 2 --warm-rounds 2 --require-icon-budget` 四轮，退出 0，原生提交最高 127.0 ms，像素上界 194.6 ms，重命名上界 177.9 ms；选中身份、同路径替换和批合并均通过。
- App Release 构建 0 警告 0 错误；独立 AOT 原生代码生成通过，现有绝对 artifacts 路径的 PublishIconWatchdog 重复拼接导致 C1083，同源守护补建后上述预览冒烟通过。真实 Explorer 拖入/拖出以及正式包由主控沙盒和正式发布入口复验，1.2、1.3 保持待验。
- 18:08:36 来宾 22621，真实 Explorer 拖入映射子目录，复制、移动、冲突取消、释放前取消及退出通过，见 [原始结果](explorer-drop.txt)。
- 组合源码 win-x64 Native AOT ZIP 748da82bb3f7b3ca61a89485221631e346ba54657291548511075acad3e7463c。独立分支 dotnet build -c Release 0 警告 0 错误，Core 63/63。22621 禁网来宾 18:19:58 [Explorer 双向实拖](explorer-drop.txt) 同哈希，随后串联预览出错，分离运行。18:21:47 排除来宾指针落在标题悬停区后，原生 MSAA、折叠、分类和重命名等检查均退出 0，见 [六项复验](fences.txt) 与 [映射监听和解除](mapping.txt)。
