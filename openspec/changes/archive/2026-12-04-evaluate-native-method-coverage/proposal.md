# 核查工具链原生启动与窗口覆盖训练

## Why

上一轮方法采集只准确命中 44 个 ILC 方法。需要确认安装的官方工具能否覆盖真实启动与短 GUI 调用，并把实际命中可靠映射到未插桩发布物。

## What Changes

对本机 VS 静态原生覆盖和 ILC 动态可达性插桩做最小验证。达到显著覆盖改进时再使用符号排序配对测工作集。

## Capabilities

mounted-host-performance。

## Impact

工具链诊断使用临时包和隔离资料。
