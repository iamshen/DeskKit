- [x] WiX 4.0.6、SDK 11.0.100 从实际 win-x64 Native AOT App/CLI 构建嵌入 CAB 的单个 MSI。user-installer.ps1 实测 msiexec /a 临时管理解包，核对用户级范围、升级表、开始菜单目标与全部四个运行文件，原生 CLI 写入并读回 SQLite 成功。未在真实用户账号注册安装产品。

- [x] 在 Windows 11 23H2 的临时 Windows Sandbox 内实装 59433ed 的按用户 MSI。使用同一便携包制作版本 1.0.0 与 1.0.1，各运行一次 msiexec /i，再对 1.0.1 运行 /x，三次均返回 0。逐步检查 LocalAppData 下的程序文件和 Windows Installer 的 ProductState / VersionString，升级后仅新版处于已安装状态，卸载后两版均已移除。升级前写入的 AppData 用户文件在卸载后仍可读。网络及共享剪贴板关闭，测试完成后关闭沙盒。两版载荷相同，本次覆盖主版本升级登记和生命周期，未测跨架构或数据库迁移。
- [x] user-installer.ps1 的 -Portable 参数逐文件比较 MSI 与便携 ZIP 的四个 SHA-256。59433ed 同版产物通过；将 MSI 配上 6e8009c 的旧 ZIP，实测报出 deskkit-cli.exe 载荷不一致。测试使用临时管理解包目录。
