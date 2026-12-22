## 1. 实施与验证

- [x] 1.1 构建带退出与重启逻辑的 AOT MSI。pwsh -File scripts/release.ps1 -Tag v1.0.22-beta.5 指定本机 WiX 4 构建 App、CLI 和便携包，退出 0。完成安装逻辑后以 python scripts/package-installer.py --version 1.0.2205 --portable publish/DeskKit-win-x64-portable.zip 指定 WiX 重打 MSI，退出 0，SHA256 4bf922ff6d9e864aa45a0ea0e56c8103ee460519fee3beb8d9b7ea881c22e02d。tests/smoke/user-installer.ps1 退出 0，四文件哈希和 SQLite 往返通过。
- [x] 1.2 运行中手动升级。Windows Sandbox 断网，pwsh -NoProfile -File scripts/run-sandbox.ps1 -Configuration 各轮 test.wsb，来宾执行 tests/smoke/live-msi-upgrade.ps1。最终两轮启动器均返回 0，结果 PASS，启动器与客户端残留 0。默认 msiexec /i UILevel 5，旧宿主退出先于 InstallValidate，InstallFinalize 后恢复，安装返回 0。官方 beta.2 PID 6732 → 4000，用户下载的 beta.4 PID 6888 → 7092，均只剩一个 1.0.2205.0，托盘存在，--desktop-menu-action settings 返回 0、可见导航 112，设置 SHA256 不变且 SQLite 待办可读。
- [x] 1.3 两个旧版均在设置打开时静默升级返回预期 1603，原进程、设置和版本保持。主动退出再静默升级返回 0，无自动启动。早期夹具在重装后立即调用旧版设置曾超时，改为首次启动等待输入空闲后先验忙碌保护，再完整复验。未模拟系统崩溃或安装事务中途取消。
