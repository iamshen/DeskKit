# 归类扩展名预置
提交 feat(rules): add archive and media extension presets to the rule editor

PRD §3.2。保留五个默认格子和现有优先级。用户选择格式组后明确点击添加，方向键浏览不改变草稿。沿用原生控件和原规则文件结构，未引入常驻组件。

Windows 22631，SDK 11.0.100。dotnet publish src/DeskKit.App -c Release -r win-x64 退出 0，Native AOT SHA256 625158EBE5E8FDBE8B354DCD43B3FD6E1411C298981F717EBA5CA2935C83303E。dotnet test DeskKit.slnx -c Release 共 57 项通过。

python -X utf8 -B tests/smoke/rule-presets.py 退出 0。零格子无参便携入口，经托盘命令打开设置页，原生组合框和按钮消息验证可用状态、三组添加和重复添加、取消不写入、原有 ZIP 与 .custom 保留、共 27 项。实际 CLI 读取所存规则，六个临时文件的目标符合预期。DESKKIT_RULE_SMOKE_KEYBOARD_ONLY=1 下 python -X utf8 -B tests/smoke/rules-editor.py 退出 0，创建、修改、删除、键盘调序、实时重分类及原文件保护通过。没有使用全局鼠标输入。1.0.18 早于此功能，后续正式打包需复验。
