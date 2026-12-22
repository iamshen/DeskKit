## Context
普通格共用用户与公共桌面目录，映射格通过 Shell 接受文件。
## Goals / Non-Goals
普通格虚拟收纳，保留映射、排序和系统外拖。
## Decisions
layout.json 用 item_owners 记录完整路径到标签 ID，过滤所有刷新入口。手动优先于自动分类。内部 OLE 投放完成后再更新布局，避免在 COM 回调中销毁窗口。
## Risks / Trade-offs
文件重命名后视作新路径。旧布局优先识别 desktop://desktop。
