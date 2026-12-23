# DeskKit 界面一致性审计

[便签、待办与月历菜单实拍](widget-menus.html) 涵盖标题右键、菜单按钮、待办行与嵌套菜单，另列操作后的状态、模拟缩放和系统高对比。

[查看菜单与提示实拍](menu-surfaces.html)。覆盖托盘、格子右键和图标悬浮提示。

[查看列表与范围控件实拍](list-controls.html)。包含列表框、下拉选项、纵向滚动条和不透明度滑块的前后对照、交互状态、缩放模拟与高对比。

[查看原生控件实拍](controls.html)。38 组前后对照、23 组缩放模拟、6 组系统高对比复核。

[查看设置、提示与提醒](interiors.html)。包含 27 组前后实拍、更新详情展开状态和八组模拟缩放复核。

[查看窗口框架的 58 组前后实拍](window-frames.html)。本轮使用 Windows 沙盒 96 DPI，对照标准标题栏、关闭热区、应用图标、圆角和阴影，并复核无框组件。

[查看设置中心、提醒和缩放复核](scaled-ui.html)。包含 52 个状态的两档模拟对照和 30 个标准缩放实拍。系统窗口按 96 DPI 标注。

2026-12-22 · 依据 [DESIGN.md](../DESIGN.md) 和[视觉令牌](../openspec/specs/design-tokens.md) · Windows x64，96 DPI

从托盘进入设置中心时，原来要在一组相似按钮间找出「外观与格子」，上方紧邻「退出并恢复原生桌面」。现在退出与保存分居两侧，外观和组件入口排在一起。另一个容易忽视的问题是键盘用户看不见当前操作目标，因此本次同时检查了真实焦点、控件名称和焦点绘制。

## 操作路径与证据

1. 在隔离桌面右击托盘图标，比较未整理、已整理、撤销后及再次编辑后的命令。再打开设置中心，遍历四个顶层页和两个子页，检查 Tab、草稿与取消。
2. 在桌面整理页新建和编辑分类规则，拖动排序。进入普通格与映射格，缩小、切换分类、拉宽、切换列表，再选中日期组首项。
3. 新建便签、修改字号、切换预览并滚动到末项，删除后从回收站恢复。新建待办，修改优先级、完成并折叠。
4. 从月历选择今天和其他日期，切换周、月与近期日程。用 Tab 进入空列表和有内容的列表，填写无效时间，再修正并保存跨日日程。
5. 呼出快捷搜索，比较无输入、空历史、有匹配、无匹配。切组、选择、打开、关闭后重开，核对索引和焦点。

截图来自本地 Native AOT 构建和隔离数据。托盘基线还参考了用户提供的已安装版截图。下图为便携测试载荷，数据路径、更新入口及右键菜单勾选状态取决于运行环境。

| 托盘分组 | 常用页 |
| --- | --- |
| ![四组托盘命令](images/ui-audit/tray.png) | ![重排后的常用页](images/ui-audit/light-settings0.png) |

[常用页调整前](images/ui-audit/before-light-settings0.png) · [桌面整理](images/ui-audit/light-settings1.png) · [快捷搜索设置](images/ui-audit/light-settings2.png) · [关于](images/ui-audit/light-settings3.png) · [外观与格子](images/ui-audit/light-settings391.png) · [轻办公组件](images/ui-audit/light-settings392.png)

## 13 项修复

每项链接指向对应提案的验收记录。优先处理可能导致误操作、状态无法辨认或键盘操作中断的问题。

| 入口 | 原有偏差与影响 | 修复后复验 |
| --- | --- | --- |
| [托盘与桌面菜单](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-22-align-desktop-menu-labels/tasks.md) | 整理、组件、设置混排，回收站先于新建，映射、显隐和退出跨入口异名，撤销不可用时消失 | 四组命令、三条原生分隔线，省略空组。10 个经典菜单命令通过隔离注册验证，首次撤销灰显 |
| [设置导航](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-22-simplify-settings-layout/tasks.md) | 导航和页名重复，退出夹在备份和子页入口之间 | 顶层正文直接显示选项，子页保留标题。退出位于左下角，保存和取消在右下角 |
| [设置表单](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-22-align-settings-ui/tasks.md) | 便携状态隔开数据目录标签和输入框，外观页焦点跳行，规则读取失败时状态与开关重叠 | MSAA 名称、Tab 顺序、错误矩形、草稿和关闭通过。PRD 已与四个顶层页和两个子页一致 |
| [规则编辑器](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-22-space-rule-editor-footer/tasks.md) | [目录属性紧贴确定按钮](images/ui-audit/before-rule-editor.png) | [新建和编辑实测间距 10 px](images/ui-audit/rule-editor.png)，鼠标拖动、键盘、保存取消通过 |
| [标题工具](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-22-align-fence-ui/tasks.md) | 小尺寸标题可用宽度降为零，聚焦时只出现一个工具 | 140 DIP 映射格保留 32 px 标题区，聚焦显示整组工具，当前项单独标记 |
| [窄格分类](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-22-adapt-narrow-fence-categories/tasks.md) | 窄窗五等分裁掉「文件夹」等名称 | [92 DIP 紧凑入口](images/ui-audit/compact.png)可展开五项。140 DIP 拉宽后选中项保持。[280 DIP](images/ui-audit/280.png) 和 360 DIP 分类文字上下空白均为 8/7 px |
| [格子列表](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-22-preserve-fence-list-metadata/tasks.md) | 选中组首文件时日期和时间消失 | 短名和长名选中后保留元数据列，相邻行像素不变，网格展开仍限于当前列 |
| [便签字号](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-22-align-note-size-units/tasks.md) | 菜单和设置写 px，实际字号随 DPI 缩放，格子字号写 DIP | 两处统一为 DIP，原值、独立覆盖和重启读回正常。[预览](images/ui-audit/preview.png)与[回收站](images/ui-audit/note-bin.png)通过滚动和恢复检查 |
| [待办优先级](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-22-distinguish-todo-priority/tasks.md) | 复选框边色是唯一区分，难以辨别高、中优先级 | [普通](images/ui-audit/priority-1.png)、[中](images/ui-audit/priority-2.png)、[高](images/ui-audit/priority-3.png)分别检测到 0、1、2 个叹号。核对[编辑器](images/ui-audit/todo-editor.png)、[窄窗](images/ui-audit/light-narrow.png)和读屏名称 |
| [月历今日环](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-22-distinguish-calendar-today/tasks.md) | [蓝环融入蓝色壁纸](images/ui-audit/before-light-calendar.png)，白色矩形实际表示焦点 | [保留蓝环并增加正文色外圈](images/ui-audit/light-calendar.png)，选中和未选中均能辨认 |
| [日程列表](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-22-show-calendar-list-focus/tasks.md) | 原生列表获得焦点，合成层只画选中态 | 获焦前、获焦、离开时的右边缘轮廓像素，空列表 0/124/0，两个非空列表均为 0/18/0 |
| [新建日程](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-22-focus-calendar-editor-errors/tasks.md) | 校验失败仅显示错误，焦点仍在保存按钮 | [错误定位](images/ui-audit/calendar-error.png)覆盖标题、开始、结束、先后关系及提前量。无错误写入，修正后跨日保存成功 |
| [快捷搜索](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-22-clarify-search-states/tasks.md) | [深色提示不易读](images/ui-audit/before-dark-search.png)，空历史展开留白，列表缺少独立焦点 | [空输入](images/ui-audit/dark-search.png)、[空历史](images/ui-audit/no-history.png)和[有结果](images/ui-audit/dark-result.png)可区分，输入框名称、方向键、分组、Esc 和重开通过 |

## 验收边界

- Release 构建无警告，Core 73 项、Engine 1 项通过。应用和 CLI 均完成 win-x64 Native AOT 发布。最终同一来宾内 23 次冒烟均退出 0，状态 PASS，启动器与客户端退出。当时使用的夹具可在提交 `f8423b5` 中查阅。
- 实拍切换了 Windows 应用明暗设置。设置中心使用系统原生控件，两个场景均为浅色。桌面组件按各自色板和透明层规则绘制。尚未制定设置中心专属暗色色板。
- 沙盒显示驱动只允许 100%。125%、150%、真实混合 DPI、跨屏热插拔、高对比度、中文输入法候选窗和完整读屏语音仍待验证。已测 MSAA 名称和焦点不能替代读屏语音测试。
- 继续保留[便签滚动](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/2026-12-22-hide-note-scrollbar/tasks.md)、[待办布局](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/2026-12-22-unify-todo-panel/tasks.md)、[日历布局](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/2026-12-22-align-calendar-agenda/tasks.md)三项原验收清单。另需在 16 DIP 字号下实测列表日期列宽，并核对极窄多标签格的读屏导航。两项均为风险，尚无完整复现证据。
- 本轮检查了主要入口和常用二级窗口。后续已补拍显示器选择、倒数日、提醒、透明度、重命名、冲突与更新提示，并检查格内搜索和清单弹窗。见[26 组原生窗口前后对照](dialog-audit.html)。未在宿主注册或安装一级菜单，未触发真实更新、冲突或破坏性操作。没有测量本轮发布包的内存和冷启动。
