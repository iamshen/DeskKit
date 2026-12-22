## 1. 准备签名工件

- [x] 1.1 生成统一版本输入并隔离原始包，校验工作流。
- [x] 1.2 验证拒绝未签返回、清理 DLL 复用和普通安装打包路径。

## 完成记录

- Windows x64，SDK 10.0.26100.0，dotnet build -c Release 0 警告 0 错误，dotnet test -c Release --no-build 通过 Engine 1、Core 71。普通 scripts/release.ps1 -Tag v0.0.0-beta.1 使用本地 WiX 4 退出 0，AOT ZIP 8,025,805 字节，两组十帧图标和 MSI 成功。
- scripts/release.ps1 -Tag v0.0.0-beta.1 -SigningDirectory publish/rehearsal -Publisher "CN=DeskKit Test" -SdkBin <SDK x64> 退出 0。tests/smoke/signing-inputs.ps1 对同目录退出 0，PASS: six unsigned inputs, matching metadata, unsigned response rejected, cleanup DLL preserved。SignTool 对未签文件返回 1 属预期。另以 v1.0.22-beta.4 样包核对，五个 PE 的数字版本 1.0.2204.0，产品版本一致。
- actionlint 两份工作流退出 0。两份 XML 路径与实际工件一致，MSI SummaryInformation 的 Subject 和 Author 均为 DeskKit。缺目录参数、复用已有目录均被拒绝。未连接签名服务、未提交凭据、未验证真实签名回传、云端工作流和安装。未创建标签或发布。
