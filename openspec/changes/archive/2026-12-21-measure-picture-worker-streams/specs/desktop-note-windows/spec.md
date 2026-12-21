## ADDED Requirements

### Requirement: 图片便签的二进制解码管道

图片读取器 SHALL 从原生管道读取尺寸和 BGRA 像素，宿主断开后结束读取。

#### Scenario: 重开及取消图片读取

- **WHEN** 图片便签反复重开、取消或遇到解码错误
- **THEN** 成功时保留相同像素，结束后释放解码器和本次标准流
