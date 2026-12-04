## Context

搜索由 App 的托盘窗口接收全局热键，Native AOT 环境已经使用 Microsoft.Data.Sqlite，面板遵循 PRD §3.6。

## Decisions

- 用 RegisterHotKey 在托盘 HWND 注册 Alt+X。托盘入口与桌面菜单动作进入同一个面板会话。若系统占用热键，托盘与桌面菜单仍可用。已注册旧版桌面菜单的用户可关闭再打开开关刷新静态命令清单。[Microsoft Learn](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-registerhotkey)
- Widgets 从当前资料目录以只读方式提供未删除便签与默认待办快照；后台构建仅存于内存的 FTS5 trigram 索引。三个及以上 Unicode 字符用参数化的字面短语 MATCH，搜索一或两个字时在同一索引内容匹配。[SQLite FTS5](https://sqlite.org/fts5.html#the_trigram_tokenizer)
- 在当前活动屏工作区显示 640×460 DIP、12 DIP 圆角的卡片，并按实际 DPI 缩放。使用 DWM 请求系统阴影，标签与结果行复用 Host 的 Direct2D / DirectWrite 及明暗色板。文本编辑使用保留输入法、可访问性和光标的原生单行编辑控件。
- Tab 切换全部、便签和待办，方向键选中，Enter 进入具体项目，Escape 或失焦关闭并释放索引和渲染资源。下次开启重读资料。便签回到该条便签，待办面板定位相应待办 ID。

## Risks / Trade-offs

本期只检索有真实打开入口的桌匣便签和默认待办清单。文件路径动作、系统索引、Everything、自定义热键和设置待各自提案交付。

Windows 可拒绝合成输入或窗口前台切换。桌面菜单从获准前台的启动进程转交搜索时，将权限交给验证通过的同账户同会话宿主进程。[Microsoft Learn](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-allowsetforegroundwindow)
