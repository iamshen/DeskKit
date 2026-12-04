# 回滚夹具

为 `scripts/DeskKit.wxs` 的测试副本加入下列条目。`Property` 和 `CustomAction` 位于 `Package`，`Custom` 位于 `InstallExecuteSequence`。用相同四文件载荷、相同包内清理 DLL、版本 1.0.3 构建。正式安装包使用原 `.wxs`。归档测试包 SHA-256 为 `2b76f14c3572863abe27d23e48ecd22e3d0c3414639bdbd08acce023a52acfe4`。

```xml
<Property Id="DESKKITFAILUNINSTALL" Secure="yes" />
<CustomAction Id="ForceUninstallRollback" Directory="SystemFolder"
              ExeCommand="&quot;[SystemFolder]cmd.exe&quot; /d /c exit /b 1"
              Execute="deferred" Impersonate="yes" Return="check" />
<Custom Action="ForceUninstallRollback" After="RemoveFiles"
        Condition="REMOVE=&quot;ALL&quot; AND DESKKITFAILUNINSTALL=&quot;1&quot;" />
```

测试脚本仅在第一遍卸载时传入 `DESKKITFAILUNINSTALL=1`，随后正常重试。
