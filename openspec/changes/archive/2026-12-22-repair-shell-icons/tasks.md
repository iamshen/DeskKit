- [x] 1.1 补齐注册及迁移检查。
- [x] 1.2 构建与实测。

## 验收记录

Release 0 警告 0 错误，Core 63/63，desktop-menu --registry-only 通过，验证缺失图标补齐、准确引用、重复启动不改写、禁用及其他应用注册保留。Native AOT ZIP 38cce1d83ade9a1f6bffa5c2b906fb957a263d0a98b06a8239e087852dbac6c3。单沙盒从 1.0.22 升级到 1.0.23 复测 [菜单与托盘](check.txt)，来宾 PASS，启动器退出 0，客户端归零。菜单验证为注册值读回，未测经典菜单像素。
