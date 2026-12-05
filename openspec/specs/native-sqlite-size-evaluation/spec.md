# native-sqlite-size-evaluation Specification

## Purpose

用可重复的原生映像和正常安装态实测评估 SQLite 编译优化。保留旧数据库兼容性和运行期保护，并以宿主与守护的整体验收数据判定是否值得交付。

## Requirements

### Requirement: 原生 SQLite 驻留对照

涉及替换 SQLite 原生载荷的内存验证 SHALL 保留源码标识、逻辑编译选项、导出 ABI 和原有 PE 安全保护，并根据真实产品入口的净工作集和交互结果判定采用。

#### Scenario: 官方 DLL 与相同工具链原生构建

- **WHEN** 评估仅改变优化级别的原生 SQLite
- **THEN** 保存同工具链的控制和候选实测 RVA，核对官方包的旧库互操作，并保存正常安装态的四窗工作集、像素刷新与恢复结果
