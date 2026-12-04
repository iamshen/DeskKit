# 便签预览清单直接切换

便签 Markdown 预览中，可点击实际复选符，也可在预览内用方向键选择清单项、按空格切换。键盘切换会让选中项进入可视区，鼠标点击标签正文不改变清单。更改只替换原 Markdown 的一个状态字符，保留其余格式和原生撤销记录。

## 正常入口复现和复验

用 `d1ebcfd` 的发布载荷启动普通空格布局便携宿主，通过托盘新建便签、原生输入框录入 Markdown，再从便签菜单进入预览。收到复选符坐标的左键按下及释放、空格后，首项仍为 `☐` 且源文仍是 `- [ ]`。同一入口另验标题原生按钮，单击从暖鹅黄切换成薄荷绿。

在 `831486b` 基线上发布 win-x64 Native AOT，执行以下复跑。最终 EXE SHA-256 为 `2E2F21C1860E71542AFC36838D9F851DD41DDAEB5261AD0959DE643E99D8DE0C`。

```powershell
dotnet test -c Release
dotnet publish src/DeskKit.App -c Release -r win-x64
python -X utf8 -B tests/smoke/note-preview-checklist.py --app <DeskKit.exe>
python -X utf8 -B tests/smoke/note-preview.py
python -X utf8 -B tests/smoke/note-markdown.py
```

Release 50 项通过。三份窗口验证最终均通过，覆盖 96 DPI、从标题入口进入预览、点击勾选、空格恢复、行内粗体和高亮、长行折行、选择后自动滚动、点末行标签无效、点末行复选符、返回编辑、原生撤销与重启精确读回。既有预览像素探针出现两次同一时点的采集失败，随后以基准和候选交替抓取都通过，最终原脚本复跑也通过。

Windows Sandbox 来宾额外通过 `note-preview-checklist.py --physical` 执行实际鼠标点击和方向键、空格与 F4。探针先用 `WindowFromPoint` 验证命中本便签，用来宾隔离便携资料进行两次启动。实测 96 DPI、选择末项后滚动位置 464 像素，原生撤销和重启读回通过。来宾使用同一基线、最终逐项 HRESULT 防护补丁之前的 EXE（SHA-256 `28806A2F53FD37CE422FCA1E4ADF999C268C26B40B632D3A3F82D3F9CEDCE771`），该补丁后的 AOT 在主机正常入口复跑。真实鼠标输入仅在来宾，剪贴板重定向关闭。

DirectWrite 命中采用实际排版范围和窗口当前 DPI，向下取左／上边界、向上取右／下边界，再用实际滚动偏移匹配客户端坐标。CsWin32 包装返回 Void，失败 HRESULT 以 COM 异常报告，逐项失败保留空框，后续索引不变。高于 96 DPI 的真实桌面未实测。MSAA 能读取整个预览含 `☐/☑` 状态的文本，键盘当前项以复选符周围的焦点框显示。各项没有独立的 MSAA 复选控件节点或独立的当前项状态宣告。

提交消息 `feat(notes): 在正文预览中直接切换内联清单`。
