## ADDED Requirements

### Requirement: 文件菜单生命周期验证

菜单隔离方案 SHALL 在替换宿主入口前验证命令执行后的资源寿命。

#### Scenario: 菜单命令返回

- **WHEN** 原生动词已返回而用户仍在使用其结果
- **THEN** 保留属性窗口与复制、剪切等命令的使用能力，并核算尚存的所有进程
