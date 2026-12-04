## Context

Windows Recent 中的文档以 Shell 快捷方式保存。桌匣需要显示和打开原始文档，并可记录自身打开的办公文档。

## Decisions

- 只读 Windows Recent 的快捷方式，使用 `IPersistFile.Load` 与 `IShellLinkW.GetPath` 得到原路径，跳过失效、非本机与非文档条目。[Microsoft Learn](https://learn.microsoft.com/en-us/windows/win32/api/shobjidl_core/nf-shobjidl_core-ishelllinkw-getpath)
- 以路径去重，取较晚的系统快捷方式时间或桌匣打开时间。桌匣仅在实现的 Shell 打开成功后更新独立缓存中的常用文档记录。预览用独立目录和缓存，不主动更改 Windows Recent。
- 最近分组无需关键词即可显示项目，也支持 FTS5 查询；路径动作使用解析出的文档路径。全部结果合并同一文档的本地文件和最近记录。

## Risks / Trade-offs

支持常见本机办公文档格式。来自应用自身 Jump List 但没有系统 Recent 快捷方式的私有记录由对应应用管理，本次未读取。
