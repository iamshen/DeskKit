# 交付

提交消息 `fix(notes): release clipboard before persisting pasted images`。

图片粘贴继续流式写入目标文件。完整复制后立即关闭剪贴板，再耐久刷新文件并登记数据库。便签仍处理源资源的失败清理。直接使用 AttachImage 的 CLI 调用仍持有其输入流。[Windows 原生剪贴板调用约定](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-getclipboarddata)

## 复现与回归

从 `e8efd56` 发布的基线 App SHA-256 为 `0DE1D8552F9CAE2330BDB30148894B3FA607A0809B8EBAA5F376D75AC599AAFF`。在禁用剪贴板重定向的 Windows Sandbox 22621.3296 中，探针写入真实 PNG 或 DIB，持有 `BEGIN IMMEDIATE`，经便签编辑控件的 `WM_PASTE` 挂附件。观察到文件字节后，写事务继续保持约 0.76 秒。外部探针在约 0.26、0.51、0.76 秒通过 `GetOpenClipboardWindow`、`OpenClipboard` 和 `GetClipboardData` 核对访问。首轮基线三种情况均保持剪贴板独占。配对夹具等待新建命令的初始窗口位置写入结束后再加锁，避免把锁卡在新建阶段。[首轮基线数据](baseline-lock.jsonl)

| 同来宾对照 | 基线在 SQLite 写锁期间 | 候选在 SQLite 写锁期间 |
| --- | --- | --- |
| PNG，解除锁后成功关联 | 3/3 次拒绝，返回 5，便签 HWND 持有 | 3/3 次可读，字节一致 |
| PNG，解除锁时便签已被软删除 | 3/3 次拒绝，返回 5，便签 HWND 持有 | 3/3 次可读，字节一致 |
| DIB，解除锁后以 BMP 关联 | 3/3 次拒绝，返回 5，便签 HWND 持有 | 3/3 次可读，字节一致 |

各轮在解除写锁前均没有数据库附件关联。两版成功的 PNG 和 BMP 各自落盘哈希一致。目标失效时均进入原生保存错误提示并移除未关联文件。写锁解除后，两版均能再读取原剪贴板内容。[来宾配对原始结果](paired-lock.jsonl)

同一候选便携包用既有 `note-screenshot-sandbox.ps1` 在正常宿主实际发送 Ctrl+V。来宾截图的 14,400 个 RGB 像素一致，系统合成 V5 的 BMP 偏移为 150，标准 V5 的偏移为 138，类掩码起始像素及尾随字节保留。[真实截图烟测](guest-screenshot.txt)

## 构建与所有权

.NET SDK 11.0.100。Release 构建 0 警告、0 错误，57 项测试通过。 `scripts/package-portable.py` 发布 App、CLI 和原生守护，退出 0。候选 ZIP 6,551,968 B，SHA-256 `FF25B83183E55D61EEF8BEE554F3CFE5A5C423BB1ED43CB83CA71A6BC2BF63DE`。App SHA-256 `6C1124A32968D432D2FA95A95F2ADC18E7A5380C9CC9EB9B9CCBB7475CA5548E`，CLI SHA-256 `FC162E360DC6B00126AB881DF7970196F2F53F37AE7B6CFA17D088DCFA08AB60`。

发布 CLI 实测成功保留 PNG 字节，未知 ID 退出 1 且没有额外图片文件或错误关联。独立 Native AOT 探针确认成功和中断复制时普通调用的源流仍由调用方持有，回调只在完整复制后且 SQLite 关联前执行一次，失败清除部分文件。

## 复跑

把基线和候选的 DeskKit.exe 及本机 SQLite DLL 分别放入 `C:\fixture\baseline` 和 `C:\fixture\candidate`。把 `clipboard-write-lock.py` 和 `tests/smoke/calendar_window.py` 放入 `C:\fixture\tests`。映射 Python x64 至 `C:\python` 与隔离结果目录至 `C:\results`，关闭剪贴板重定向，以 Windows PowerShell 的 `-STA` 运行 [来宾入口](run-clipboard-sandbox.ps1)。若同一夹具还包含候选 `product.zip` 和 `tests/smoke/note-screenshot-sandbox.ps1` 的复制件，入口继续跑实际截图与 V5 烟测。

所有权探针用 `dotnet publish <AttachmentProbe.csproj> -c Release -r win-x64 -p:DeskKitRepo=<仓库绝对路径> -o <隔离输出>` 发布，运行 `DeskKit.AttachmentProbe.exe`。
