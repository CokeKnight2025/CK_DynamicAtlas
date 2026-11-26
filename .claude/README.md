# Copilot / AI 定制资源

本目录存放本项目给 AI 助手用的**自有资源**（logo、生成脚本等）。

## UnitySkills 技能的正确安装方式（不要再手动桥接）

UnitySkills 包（`Packages/com.besty.unity-skills@*`）已被我们 **Embed 并扩展**：
`Window > UnitySkills > AI Config` 面板提供 **VS Code Copilot** 和 **Kimi Code** 卡片，点击
**Install (Project)** 会把全部 74 个技能模板安装到对应工具识别的目录：

```
.github/skills/unity-skills/     ← Copilot 项目级
~/.copilot/skills/unity-skills/  ← Copilot 用户级（Install Global）
.kimi-code/skills/unity-skills/  ← Kimi Code 项目级
~/.kimi-code/skills/unity-skills/ ← Kimi Code 用户级（Install Global）
```

包更新后在对应卡片上点 **Update (Project)** 即可同步最新模板。

## 历史说明

早期曾用 `.claude/skills/` + NTFS Junction 把 `Library/PackageCache` 里的技能
桥接给 Copilot。该方案已废弃（联接已删除），原因：

- 面板一键安装是官方路径，团队成员无需手动建联接；
- `.github/skills/` 是 Copilot 项目级技能的标准位置，可被 git 提交共享。

## 本目录文件

- `unity-skills-logo.png` / `-flat.png` / `-icon.png` — UnitySkills × Copilot 桥接 logo（PIL 生成）
- `make_logo.py` — logo 生成脚本（改配色后重跑即可）
- `make_copilot_icon.py` — 面板 Copilot 卡片图标生成脚本（产物在包内 `Editor/UI/Icons/copilot.png`）
