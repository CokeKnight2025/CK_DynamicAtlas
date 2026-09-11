# Quick Start — CK Dynamic Atlas 最小示例

第一次接入 Dynamic Atlas 的**最小可运行闭环**。加载**随 Sample 自带**的 Kenney CC0 emotes 素材（`Emotes/`，30 张像素风小图），演示 **加载 → 检查 → 释放 → 重排 → 检查** 全流程，并在 Console 输出结构化判定（✔/✘）。

## 资源预算

| 项 | 值 |
|---|---|
| 素材 | `Emotes/` 30 张 emote PNG（≈5 KB，Kenney CC0，随包自带、不依赖 Full Demo） |
| 场景 | 任意空场景挂一个组件即可，无包外资源引用（不依赖 URP） |
| 图集 | 3 个（qs_small / qs_medium / qs_large，各 10 张），256×256 小图集便于触发重排 |

## 使用步骤

1. **生成数据**（Editor）：菜单 `Tools/CK/DynamicAtlas/Samples/QuickStart/Generate Data`
   - 把 `Emotes/` 素材按固定清单复制成分组源图 → 调用核心压缩管线 → 原子提交到 `StreamingAssets/QuickStartAtlas/`。
2. **运行**：把 `QuickStartDemo` 组件挂到场景任意 GameObject（勾选 `autoRun`），进入 Play。
   - 或在 Inspector 右键组件标题选 `Run Demo` 手动触发。
3. **看结果**：Console 输出 4 项判定——
   - `[判定1]` 全部加载成功且图集占用 > 0
   - `[判定2]` 已创建可显示 Sprite
   - `[判定3]` 释放第一组后占用回落
   - `[判定4]` 触发水位重排并收到 `OnDataRepacked`

## 判定逻辑（可复用为测试 harness）

`QuickStartDemo` 同时是一份**带判定的验收脚本**：每个环节输出 `✔ PASS / ✘ FAIL`，可直接作为「接入是否正确」的冒烟验证。判定标准印在脚本注释里，不依赖人工目测像素。

## 与 Full Demo / Benchmark 的关系

| Sample | 目标 |
|--------|------|
| **Quick Start**（本目录） | 首次接入，最小闭环，小数据确定性 |
| Dynamic Atlas Demo | 多图集压力、传统 SpriteAtlas 对比、Kenney 素材 |
| Packer Benchmark | 纯装箱算法正确性与性能负载（无外部图集资源） |

三者类名 / asmdef / 数据目录相互隔离，可共存导入，互不覆盖。
