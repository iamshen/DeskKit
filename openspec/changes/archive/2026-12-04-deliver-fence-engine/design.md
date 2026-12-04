## Context
M1 基线 779f931，实测 Win11 22631 单屏。M2 采用 PRD §3.2、§3.6、§8 和正式数据结构。
## Decisions
只读枚举用户桌面与公共桌面，映射维持原路径。Shell 交付去抖后的内容变更，Host 按 Direct2D/DirectWrite 令牌绘制，Core 保存布局，App 在宿主线程装配。集成与冒烟使用临时目录、便携数据和隔离窗口。
## Risks / Trade-offs
按 PRD 从文件变化至视图更新核对 200ms，合计测量宿主及守护常驻内存。记录已覆盖配置。
