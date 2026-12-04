# 交付记录

Windows 11 22631，SDK 11.0.100。基线 e5bfb07 与候选分别执行 dotnet publish src/DeskKit.App -c Release -r win-x64。measure.py 使用真实便携宿主与临时零格子布局，按全局快捷键注册、托盘响应的同一阶段读取 GetProcessIoCounters。172 B 布局：基线读取 344 B，候选 172 B。增加 2,097,152 B 合法扩展字段后，基线读取 4,194,648 B，候选 2,097,324 B。Ctrl+Alt+K 注册及退出释放均成功，不支持的旧键值回退 Alt+X。字段用于放大布局 I/O 差异，不代表典型用户配置；此项未测四窗驻留差值。

从仓库根用 python -X utf8 -B <本案的 measure.py> --baseline <旧版EXE> --candidate <候选EXE> 复跑。search-hotkey.py 在原生窗口验证快捷键冲突保留原绑定、修改后唤起、重启恢复与退出释放，退出 0。Release 单测通过 49 项。
