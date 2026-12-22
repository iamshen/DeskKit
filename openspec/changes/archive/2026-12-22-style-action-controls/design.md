## Context

沿用 `DESIGN.md` 中的动作层级、原生输入和可访问性要求，短表单尺寸继续遵循 `align-compact-dialogs`。参考经典雾白主色与中性色，统一公共控件色彩。现有窗口尺寸、文字和命令不变。

## Decisions

普通按钮绘制采用 6 DIP 圆角，主操作使用公共 Accent、AccentHover、AccentPressed 色，次操作使用 White、Hover、Pressed 加中性描边。复选框以 16 DIP、4 DIP 圆角框居中，在右侧预留 7 DIP 后使用现有字体绘制标签。选中框使用蓝色与白色勾选，未选中框使用白色与中性色。禁用状态降低强调程度。尺寸通过当前 DPI 换算。

使用原生按钮 HWND 和原生文本、BM_GETSTATE、BM_GETCHECK 及 WM_QUERYUISTATE，保留焦点、快捷键、按下、勾选、禁用及系统辅助技术。公共窗口子类提供鼠标悬停状态和父底色，负责原生高对比回退。正常绘制后恢复临时 GDI 资源。

## Risks / Trade-offs

现有按钮大小可能受 DLU 到像素的换算影响，需实拍检查在 96、120、144 DPI 下的文字、圆角和复选框间距。任务集成后应执行真实键盘与鼠标操作、切换高对比和核对禁用状态。物理缩放或读屏无法实测时记录缺口。
