## Context

原路径为 32 位 BGRA 和 StretchDIBits。

## Decisions

先取真实 WIC 字节再核算索引和调色板。比较仅 RGB 和完整 BGRA，超过 256 色直接沿用 32 位，不舍弃透明度。
