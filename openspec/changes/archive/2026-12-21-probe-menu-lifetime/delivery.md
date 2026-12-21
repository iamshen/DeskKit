# 文件菜单短进程实测

提交信息 test(shell): probe native menu lifetime

## 结论

保留宿主内原生文件菜单。实验只评估命令返回即退出的进程。复制和剪切返回后已失去可查询的文件路径，属性页也未保留。因基本动词失败，未将诊断接入产品，未对该路径声称粘贴、第三方扩展、修饰键和动态子菜单全面兼容。

## 无插桩对照

用 238aef5 的同一 win-x64 Native AOT 诊断程序，真实挂载四窗，切换环境变量控制宿主内显示或由同一 EXE 副本在独立 STA 创建菜单所有者。两个分支使用同一 FileContextMenu 与原生消息转发。按宿主、守护、仍在运行的同名子进程逐个读取工作集求和。窗口消息触发菜单，读取真实 HMENU 后等待 300 ms 采样，Esc 取消后等待 5 秒。两臂同一来宾依次运行，首开有先后顺序效应。

| 指标 | 宿主 | 短进程 |
| --- | ---: | ---: |
| 四窗初始 B | 27,119,616 | 26,365,952 |
| 菜单首次出现 ms | 154.03 | 116.92 |
| 首次打开 B | 49,549,312 | 67,067,904 |
| 取消后 B | 40,222,720 | 26,931,200 |

复制、剪切前分别清空来宾剪贴板，再按实际菜单项坐标点击。菜单关闭后 1.2 秒，宿主两次 CF_HDROP 都能提取 z00.txt，短进程两次均无该格式。属性命令后宿主可见 z00 属性对话框，短进程无对话框。两臂退出守护均归零，Explorer 恢复。原始记录含每个 PID 的工作集及菜单标签。[未插桩实测](events.jsonl)

## 复跑

分别在 238aef5 上用 git apply 应用 diagnostic.patch 或 traced.patch，执行 dotnet publish src/DeskKit.App -c Release -r win-x64 -o <输出目录>。无插桩 EXE SHA256 为 4472C2F27BD64AEDD580BB127C5BCFAC1AD00C2F68235A0C1AC01024BDFC76A2，命令返回插桩为 A75367804107B3B9AC48CC73EC937026CC237D0719068C3A33C0E7E5644680CB。另应用 fixture.patch，将 tests/smoke 复制为来宾 C:\fixture\tests，放入案内两个 Python 文件。发布目录放入 C:\fixture\app，补入 1.0.13 的 deskkit-cli.exe。禁网且关闭剪贴板重定向的 Windows Sandbox 内映射只读输入、C:\python 的 Python 3.13 及空白可写 C:\results，执行 run.ps1。来宾自动关机。两份产品诊断补丁均只用于隔离实测。

## 调用核对

第二个来宾记录了每次 IContextMenu.InvokeCommand 的返回码。宿主 PID 6580 与三个独立进程 6916、7036、7124 的复制、剪切、属性命令 ID 依次均为 26、25、20，偏移一致，六次 HRESULT 全为 0，取消分支没有调用。短进程退出后再次丢失两次 CF_HDROP 及属性页。两轮探针均正常结束，退出码 0 表示观测完成。[命令日志](invoke.txt) [插桩实测](traced.jsonl)
