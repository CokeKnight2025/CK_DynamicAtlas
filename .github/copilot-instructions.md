# Copilot Instructions — CK_DynamicAtlas

## Unity 项目环境

- Unity 2022.3，URP 14 渲染管线，C# 为主。
- 本仓库包含 DynamicAtlas / RuntimePacker / Helper / SAS 等本地包（见 [Packages/com.ck.dynamicatlas](../Packages/com.ck.dynamicatlas)）与 Assets 下的运行时/编辑器代码。

## UnitySkills（com.besty.unity-skills）REST 自动化

本项目已接入 **UnitySkills 2.4.2**（已 Embed 到 `Packages/com.besty.unity-skills@*` 并扩展了 VS Code Copilot 支持），它在 Unity Editor 内启动一个本地 REST 服务器（端口 8090–8100），暴露 776 个编辑器自动化 skill。技能模板已通过面板安装到 `.github/skills/unity-skills/`（含 `SKILL.md` 总入口、`skills/<模块>/` 74 个模块文档、`scripts/unity_skills.py` 助手、`references/` API 领域文档），Copilot 按需加载。

> **⚠️ 重点提醒：本机服务器常在 8091 端口**（8090 经常被其他进程占用）。各 Session 最常见的问题就是只试 8090 找不到服务器——**8090 不通立刻试 8091**，不要直接判定服务器没开。

在 Unity 中选择 **Tools → UnitySkills → Copy Access Token**，并在客户端进程中设置 `UNITY_SKILLS_TOKEN`。直连 REST 时，每个请求都要带 `Authorization: Bearer <token>`。在编辑器中批准待处理请求和修改白名单。

### 使用规则（重要）

1. **先握手**：第一次调用前探测 `GET http://localhost:<端口>/health`，**按 8091 → 8090 → 8092–8100 的顺序依次尝试**（本机 8091 概率最高），读取 `currentMode`（approval / auto / bypass）。找到可用端口后记下来，本次会话后续请求都用它。
2. **approval 模式**：写操作返回 `MODE_RESTRICTED` 时，走 grant 协议（`/permission/grant` 单次授权执行），`MODE_FORBIDDEN`（Delete / PlayMode / Reload 类）不要尝试 grant。
3. **先 dryRun 再执行**：任何首次使用的 skill，先 `POST /skill/<name>?mode=dryRun` 校验参数，返回 `valid: true` 后再正式调用；不要凭描述猜参数。
4. **批量优先**：2 个及以上同类操作用 `_batch` 版本或 `POST /skills/batch`；多步有依赖时先 `workflow_plan`。
5. **技能发现**：意图明确时用 `GET /skills/recommend?intent=<词>&topN=10&includeSchema=true`；浏览目录用 `GET /skills?brief=1`。Python 助手见 `.github/skills/unity-skills/scripts/unity_skills.py`（辅助函数名不是 skill 名，不能 POST）。
6. **模块路由**：74 个模块的 SKILL.md 在 `.github/skills/unity-skills/skills/<模块>/SKILL.md`，含各模块的防幻觉清单与 guardrails，动手前读对应模块文档。
7. **服务器不通**：先确认 8090–8100 全部试过（**尤其 8091**，本机最常见）；仍不通再检查 `Library/UnitySkills/cli_config.json`，不存在或未启用说明 CLI 冷启动未开，提示用户在 Unity 里打开 `Window > UnitySkills` 面板启动服务器，不要建议安装未要求的工具。
8. **技能模板同步**：包更新后在 `Window > UnitySkills > AI Config > VS Code Copilot` 点 **Update (Project)** 刷新 `.github/skills/unity-skills/`。

## 代码约定

- 编辑器扩展代码放 `Editor/` 目录并使用对应 `.asmdef`（如 `DynamicAtlas.Editor`）。
- 运行时代码不引用 `UnityEditor` 命名空间。
- **UnitySkills 适配层隔离（Phase A / W-02）**：核心 `CK.DynamicAtlas.Editor` **不引用** UnitySkills；公共业务逻辑在 `Editor/DynamicAtlas/DynamicAtlasEditorService.cs`（纯 UnityEditor API，PackageInfo 路径解析）。REST skill 薄封装在 `Editor/UnitySkillsBridge/`（程序集 `CK.DynamicAtlas.Editor.UnitySkillsBridge`），用 `versionDefines`（`com.besty.unity-skills` → `CK_DYNAMICATLAS_UNITYSKILLS`）+ `defineConstraints` 门控——无 UnitySkills 宿主时该程序集不编译，核心包可独立安装。
- 生产构建钩子在核心 `Editor/DynamicAtlas/AtlasBuildPreprocess.cs`（不依赖导入 Sample）；压缩经 `AtlasDataCompression.Execute()`（原子写入 Temp 暂存→逐条核验→原子替换，失败返回 `LastError`）。
- 正式 NUnit 测试在 `Packages/com.ck.dynamicatlas/Tests/`（`CK.DynamicAtlas.Tests.Editor` / `.Runtime`，`defineConstraints=UNITY_INCLUDE_TESTS`、`autoReferenced=false`）；外部 Git 消费者需在宿主 manifest 加 `testables: ["com.ck.dynamicatlas"]`（见包 `Documentation~/Testing.md`）。
- Unity YAML（.unity/.prefab/.asset）编辑遵循 `.github/skills/unity-skills/skills/yaml-editing/SKILL.md` 的规则，避免破坏序列化引用。
