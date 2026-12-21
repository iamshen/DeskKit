## RENAMED Requirements

- FROM: `### Requirement: 使用五页原生设置导航`
- TO: `### Requirement: 使用四项原生设置导航及高级子页`

## MODIFIED Requirements

### Requirement: 使用四项原生设置导航及高级子页

桌匣 SHALL 提供常用、桌面整理、快捷搜索、关于四项原生键盘导航。常用页提供外观与格子、轻办公组件子页入口，保留原有设置与可访问名称。关闭窗口时销毁设置窗口及其子控件。

#### Scenario: 切换页面时保留草稿
- **WHEN** 用户编辑设置并切到其他页面再返回
- **THEN** 草稿仍在，保存或取消行为与单页一致

#### Scenario: 关闭后重开设置
- **WHEN** 用户关闭设置并再次从原有入口打开
- **THEN** 重新创建窗口，自常用页开始并显示已保存的设置
