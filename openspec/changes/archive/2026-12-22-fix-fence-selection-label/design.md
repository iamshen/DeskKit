## Context
设计令牌要求默认两行，选中展开。
## Decisions
复用 FenceCells.Origin 与单元宽度，按实际字体测高，仅在展开溢出时补绘底色。
## Risks / Trade-offs
长名在底部需向上收进视口。对比不同宽度的相邻列及选中名称像素。
