# 交付信息

提交消息：fix(desktop): keep unfiled icons accessible after organization

2026-12-21 在 238aef5 上执行 dotnet publish src/DeskKit.App -c Release -r win-x64 --no-restore，原生文件 SHA256 为 C2AA9E166BB7A83BA3263B1B725DAD30F4ACDB7C20FCBA5CCA665CAD01312B01。禁网、禁剪贴板重定向的 Windows Sandbox 22621 内复制 EXE、守护与 SQLite 到便携目录，无参启动。通过托盘 WM_COMMAND 6 整理，规则排除 ignore.cmd，关闭自动归类后新增 later.cmd。用 WindowFromPoint 核实命中，再用鼠标双击，逐个读取命令生成的标记，重启复验。WM_COMMAND 60 撤销后原桌面窗口恢复。再次整理并关闭，在隔离快照将五格铺满屏宽，规则改指不存在的分类，重启验证图标列和分类不重叠，空白点透。两次拖动文档格分别下移 40 px，重启后宽度仍为 381 px。再次打开两文件，右键弹出原生菜单并按 Esc，按 Ctrl 拖至 Explorer，逐字节核对原件和副本。来宾退出码 0。[主机留存输出](native-session.txt)

整合 50d06ff 后复跑相同 Native AOT 命令，SHA256 为 E664C02C0CF573B295BD8F4A8346D98A18C4B7A06E7191B5652F34665105BC9F。dotnet test -c Release --no-restore 通过 56+1 项。python tests/smoke/fence-organization.py 返回 automatic=True 及 False 的 exclusion=True refreshed=True repeat_stable=True，两个模式都从格外打开排除项，关闭自动时还能打开新增文件。python tests/smoke/rules-policy.py 返回 native_rules=True automatic_refresh=True excluded_from_existing_fence=True cancel=True restart=True preserved=True malformed_untouched=True，原生设置保存排除后可从格外打开，取消修改后仍保留，重启清除排除后从分类格恢复打开。上述命令退出码均为 0。合并后的复验使用隔离预览，实机记录对应前述 238aef5 加本案改动。
