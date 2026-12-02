# Copilot instructions for CK_DynamicAtlas

## Unity environment

The development host uses Unity 2022.3, URP 14 and C#. The package contains DynamicAtlas, RuntimePacker, Helper and SAS. Host-specific runtime and Editor code also lives in Assets. [Package source](../Packages/com.ck.dynamicatlas)

## UnitySkills REST automation

The host embeds UnitySkills 2.4.2 with extended VS Code Copilot support. Its Editor-side REST service uses ports 8090–8100 and exposes 776 Editor operations in this setup. The panel installs templates in `.github/skills/unity-skills/`, including a root SKILL.md, 74 modules under skills/, a Python helper and API references. Copilot loads them as needed.

Copy the credential from **Tools → UnitySkills → Copy Access Token** in Unity and set `UNITY_SKILLS_TOKEN` in the client process. Send `Authorization: Bearer <token>` with direct REST requests. Approve pending requests and manage the allowlist in the Unity Editor.

1. Check `GET http://localhost:<port>/health`. This host often uses 8091 because another process occupies 8090. Try 8091, then 8090, then 8092–8100. Read `currentMode` (approval, auto or bypass) and reuse the working port for the session.
2. In approval mode, handle `MODE_RESTRICTED` writes through the single-operation `/permission/grant` protocol. `MODE_FORBIDDEN` operations such as Delete, PlayMode or Reload cannot use a grant.
3. Validate a new skill's arguments with `POST /skill/<name>?mode=dryRun`. Execute after receiving `valid: true`.
4. For two or more similar operations, use the matching `_batch` operation or `POST /skills/batch`. For dependent steps, use `workflow_plan` first.
5. Discover by intent with `GET /skills/recommend?intent=<term>&topN=10&includeSchema=true`. Browse with `GET /skills?brief=1`. The helper is `.github/skills/unity-skills/scripts/unity_skills.py`. Its Python function names are separate from REST skill names.
6. Consult `.github/skills/unity-skills/skills/<module>/SKILL.md` for each module's checks and constraints.
7. If every port fails, inspect `Library/UnitySkills/cli_config.json`. A missing or disabled configuration indicates that CLI cold start is unavailable. Open **Window → UnitySkills** in Unity to start the service.
8. After an upgrade, use **Window → UnitySkills → AI Config → VS Code Copilot → Update (Project)** to refresh templates.

## Code conventions

- Place Editor extensions under Editor/ with the relevant assembly definition. Keep runtime code independent of UnityEditor.
- Phase A / W-02 isolates UnitySkills. Shared Editor logic and PackageInfo path resolution live in `Editor/DynamicAtlas/DynamicAtlasEditorService.cs`. REST adapters live in `Editor/UnitySkillsBridge/`. The assembly uses a version define for `com.besty.unity-skills` (`CK_DYNAMICATLAS_UNITYSKILLS`) and a define constraint, so the core package works in a host without UnitySkills.
- The core build hook is `Editor/DynamicAtlas/AtlasBuildPreprocess.cs`. It works independently of samples. `AtlasDataCompression.Execute()` stages output in Temp, validates entries, replaces outputs and reports failure through `LastError`.
- Package NUnit tests are under `Packages/com.ck.dynamicatlas/Tests/`. The Editor and Runtime test assemblies use `UNITY_INCLUDE_TESTS` and disable auto-reference. Git-installed consumers add the package to the host manifest's testables array. [Testing](../Packages/com.ck.dynamicatlas/Documentation~/Testing_EN.md)
- For Unity scene, prefab and asset YAML, follow the repository's YAML editing guide to preserve serialized references. [YAML editing guide](skills/unity-skills/skills/yaml-editing/SKILL.md)
