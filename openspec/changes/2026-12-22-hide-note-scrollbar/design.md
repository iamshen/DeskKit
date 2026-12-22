## Context

截图三中只有一行文字，右侧仍显示灰色轨道和上下箭头，打断了便签底色。 以 PRD §3.6 和 [设计令牌](../../specs/design-tokens.md) 为基线，按 96 DPI 设计，沿用 Direct2D / DirectWrite 与 Per-Monitor DPI V2。

## Decisions

原生 EDIT 的 0x210044 同时包含 WS_VSCROLL 与 ES_AUTOVSCROLL。移除可见滚动条样式，保留多行、自动纵向滚动及 Tab 焦点。沿用 32 DIP 标题栏和正文四周 8 DIP 留白，释放的宽度用于换行，不用遮罩。

## Risks / Trade-offs

验证无滚动条时原生滚轮行为，若失效仅在正文内按系统滚轮设置转发滚动，避免重复处理。保持预览、图片分区、置顶切换、撤销与保存逻辑。
