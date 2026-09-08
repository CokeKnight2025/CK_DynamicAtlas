# 进度记录（plan.md）

> 多 session 协同进度追加文件。每个任务包完工后追加一行。

| 日期 | 任务包 | 进度 | 证据 |
| --- | --- | --- | --- |
| 2026-09-07 | T1 测试基线程序集 | ✅ 完成 | Tests.Editor/Tests.Runtime 程序集编译零错；EditMode 冒烟 4/4、RectPacker 契约 5/5、GuillotierePacker 契约 5/5 全绿 |
| 2026-09-07 | T2 测试替身边界 | ✅ 完成 | Runtime.dll 重编译零错；新增 IAtlasClock/IStreamingSource/DefaultStreamingSource 接缝；InjectionSmokeTests 5/5 通过；EditMode 全套 239/239 绿 |
| 2026-09-07 | T3 缺陷复现用例 | ✅ 完成 | 新增 FakeAtlasClock/FakeStreamingSource 替身 + R-01/R-02/R-04/R-05/R-07 共 10 个复现用例（全部 [Ignore]）；摘 R-01 Ignore 抽查 2/2 必红（失败模式与根因一致）；带 Ignore 全套 19/29 绿、0 失败、10 skipped |
| 2026-09-07 | F1 R-01/R-02 修复 | ✅ 完成 | ResidentBytesStreamer.Init 赋值 _releaseTicks；AtlasManager.Init 生成 cfg 快照传入 Loader/两个 Streamer，消除运行时对 DynamicAtlasConfig.Default 的引用；与 T3 协调把 R-02 用例改为实例反射+快照断言并摘掉 R-01/R-02 Ignore；编译零错，R-01 2/2、R-02 2/2 绿，全套 EditMode 242/249（唯一失败在第三方 UnitySkills 迁移幂等用例，与 F1 无关） |
| 2026-09-07 | C1 构建原子性与增量 Android | ✅ 完成 | C3：压缩输出先写 Temp 暂存+逐条核验（offset/length 合法、文件非空、长度总和一致）后原子替换 StreamingAssets，失败不动旧产物（新增 LastError 结构化失败）；C4：Android SASManaged 按本次清单增量同步（不整体删建、up-to-date 跳过、只清理本清单辖区过期条目）。实测：正常路径压缩成功且 150 个产物内容一致全部跳过覆盖；源缺失失败路径旧产物零破坏、无暂存残留；编译零错；EditMode 冒烟 4/4 绿 |
| 2026-09-08 | C2 Build Player 验收 | ✅ 完成 | 干净工程（不导入 Sample，程序生成 BC7 源图）批处理 Build Player：Windows 与 Android 均 rc=0 构建成功；Windows 产物 sasdata+manifest 存在且 3 条目 offset 累计==文件长（229B）核验通过；APK 内 SASManaged/TestAtlas.sasdata.mp4 与 sasdata 字节一致；失败路径（源缺失）构建被中止且不产出伪成功包 |
| 2026-09-08 | E1 第三方与路径盘点 | ✅ 完成 | 已核实 UnitySkills 嵌入版 + K4os LZ4 DLL + Android 两个 `.so` + Kenney Demo 素材；记录版本/来源/哈希/已知限制，补齐 [Packages/com.ck.dynamicatlas/THIRD-PARTY-NOTICES.md](Packages/com.ck.dynamicatlas/THIRD-PARTY-NOTICES.md) 与 [Packages/com.ck.dynamicatlas/Documentation~/ThirdParty.md](Packages/com.ck.dynamicatlas/Documentation~/ThirdParty.md) |
| 2026-09-08 | P1-A：F2 R-03/R-05/R-07 修复 | ✅ 完成 | GuillotierePacker.Deallocate 补 index 范围+世代+Kind==Alloc 校验；IPackRequest 增 HasAcceptedPackResult + AtlasPacker 回查释放取消任务的迟到装箱结果；AtlasManager.OnDestroy 完整回收（_isDestroyed 闸、DisposeContainers、销毁 runtimeAtlas、空安全 FreeAll），双流 OnDestroy drain 结果队列+Update 兜底回收迟到 NativeArray。R03/R05/R07 用例转绿 |
| 2026-09-08 | P1-A：F3 R-08 配置校验 + R-04 清单收尾 | ✅ 完成 | DynamicAtlasConfig.Validate（atlasSize 2 的幂/padding 4 倍数/水位关系/正数字段/支持 TextureFormat）接入 AtlasManager.Init 与 AtlasDataCompression.Execute（含 compressionPadding==padding 一致性）；enableDebugCanvas 接通开关；图集清单写入 #v2 头（schemaVersion/format/padding/LZ4），AtlasDataLoader 解析校验一致性与 LZ4 长度字段。R04 2/2、R08 9/9 转绿 |
| 2026-09-08 | P1-A：D1/D2 文档与示例闭环 | ✅ 完成 | EditorBuildSettings 清除 2 个失效场景引用；API.md 更正 ReadAllBytes(Android NSE)/构建钩子/7 skill/MCP 未实现；根+包 README 最小示例补 using+源图约定+Handler 完整闭环（经编译验证零错） |
| 2026-09-08 | P1-A 全套回归 | ✅ 完成 | EditMode 全套 261/261 通过、0 失败、0 跳过（含摘 Ignore 的 R-04/R-05/R-07 与新增 R-03/R-08）；编译零错 |
