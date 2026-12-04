fix(notes): 保留剪贴板截图的原始像素

以 `41a9904` 上的修复版发布到 Windows Sandbox 来宾 Windows 11 22H2 22621.3296。`DeskKit.exe` SHA-256 为 `302839EC744E414ECAA8612CE1FD53E17417C147E713C7A5C40C8DD210EF9D8F`。

Windows Sandbox 禁用网络和剪贴板重定向。将 `tests/smoke/note-screenshot-sandbox.ps1` 作为 `run.ps1` 与含 Native AOT `DeskKit.exe`、`DeskKit.Guard.exe`、`deskkit-cli.exe`、`e_sqlite3.dll` 和 `portable.flag` 的 `product.zip` 一起映射到只读 `C:\fixture`；将新空目录映射到 `C:\results`。来宾登录命令使用 `powershell -STA -WindowStyle Hidden -NoProfile -ExecutionPolicy Bypass -File C:\fixture\run.ps1`。夹具使用空格子布局和正常宿主，在来宾独立置顶便签确认正文编辑框真正取得输入焦点。来宾从可见彩色窗口截取 160×90，写入并独立读回来宾剪贴板，再发送 Ctrl+V；宿主剪贴板与物理输入未参与。

```text
guest clipboard PNG=False DIB=True DIBV5=True
screenshot BMP bfOffBits=150; all 14400 RGB pixels match
standard V5 bfOffBits=138; mask-like initial pixels and trailing bytes preserved
PASS guest screen 160x90, focused native Ctrl+V, all 14400 RGB pixels match, body and normal exit verified
```

未修复版的文件头偏移为 138，首像素由 FF4500 变为 4169E1，BMP 后续字节和剪贴板 V5 一致。修复后对照的标准 V5 使用相同开头的 12 字节与尾随 12 字节，且另提供对应经典 DIB，确认有效像素仍从标准位置开始。

`dotnet build -c Release --nologo` 为 0 警告、0 错误；`dotnet test -c Release --no-build --nologo` 通过 49 项；`dotnet publish src/DeskKit.App -c Release -r win-x64 --nologo` 和 CLI 等价发布成功。宿主 `powershell -NoProfile -File tests/smoke/note-windows.ps1` 与 `python -X utf8 -B tests/smoke/note-storage.py` 通过。支持版本 Win11 24H2+ 与实际双屏交互留在 M4 父案。
