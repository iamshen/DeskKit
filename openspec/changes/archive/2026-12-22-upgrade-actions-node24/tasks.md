## 1. 升级并验证工作流

- [x] 1.1 检查工作流引用、官方运行时和 actionlint。
- [x] 1.2 使用本地夹具验证下载比对与失败条件。

## 完成记录

远端复验须在 main 推送后手动触发，以 GitHub 运行日志和检查注释为准。

- GitHub 官方 action.yml 确认 checkout@v7、setup-dotnet@v6、upload-artifact@v7、download-artifact@v8 均使用 node24。actionlint .github/workflows/build-test.yml .github/workflows/signpath-rehearsal.yml 退出 0。
- PowerShell 7.7 从工作流提取最后一步，使用本地六件演练工件的临时副本执行。PASS: 6 downloaded signing inputs match by name and SHA256。extra、missing、modified 三个负例均拒绝，退出 0。
