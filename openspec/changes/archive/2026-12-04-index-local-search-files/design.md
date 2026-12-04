## Context

沿用 Alt+X 的正常宿主与预览入口。可重建的文件名索引使用独立缓存库；用户文档和资料库保持原样。

## Decisions

- 首次展开搜索后在低优先级线程进行目录核对。默认本机桌面、文档及 Windows 下载目录；`settings.json` 的 `search.index_roots` 可覆盖，空数组停止遍历。目录递归跳过隐藏项、系统项、重解析点及产品缓存目录。窗口关闭时取消未完成的核对。
- 扫描收集临时快照，SQLite 事务只把新增、变化、删除记录应用到持久索引。搜索按文件名和扩展名给出结果，中文短词使用同库字面匹配，搜索不读取文件正文。
- Enter 调用默认应用或打开目录，Ctrl+Enter 通过 Shell 打开父目录并选中，Ctrl+C 复制完整路径。编辑框选中文字时保留系统文本复制。[Microsoft Learn](https://learn.microsoft.com/en-us/windows/win32/api/shlobj_core/nf-shlobj_core-shopenfolderandselectitems)

## Risks / Trade-offs

当前本地索引每次打开面板核对配置根。极大的目录首轮需要等待，关闭面板时取消，保留上次已提交的缓存。即时监听、Everything、应用和最近文档按后续提案验收。
