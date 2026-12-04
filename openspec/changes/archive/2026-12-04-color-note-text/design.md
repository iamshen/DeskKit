# 设计

正文源使用有限的 `<span style="color:#RRGGBB">…</span>` 内联写法。Core 仅解析这一种颜色声明，使用纯正文与 UTF-16 样式范围表示显示内容。App 在已有的正文格式菜单修改选区，保留原生撤销。Host 将受支持的主题预设映射到当前明暗模式，通过 DirectWrite 绘制效果着色，不解释其他 HTML。
