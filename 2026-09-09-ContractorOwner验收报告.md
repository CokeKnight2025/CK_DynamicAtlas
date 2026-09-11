# CK Dynamic Atlas — Contractor Owner 完整验收报告

- 验收日期：2026-09-09。
- 结论：**不通过，退回整改。** 最近两次提交存在已复现的验收阻断项；原始完整工程改造计划也尚未全部交付。
- 审查范围：从 `ee171744a64c4ca791f0430bce29206cc76267b3` 到 HEAD 的 84 个变更文件，以及相关未改调用链、原评估/建议、主控手册与交付记录。
- 重点提交：`edb407b9b2b3557ea5c9ab22659cd48b1b795bff`（P0）与 `1220baa3968b3ce4f409d2e49e932af9d182aa84`（P1-A）。
- 身份与标准：独立 Contractor Owner；以可观察行为和可重复证据决定验收，不以 Worker/Leader 的“已完成”记录代替验证。
- 本轮仅新增本报告与[实测证据 MD](<D:/OpenSource/CK_DynamicAtlas/Docs/Reviews/2026-09-09-ContractorOwner验收实测证据.md>)，不实施功能修复。原有两份评估 MD 保留。

## 1. 验收决定

| 验收对象 | 决定 | 依据 |
|---|---|---|
| P0 提交 | 不通过整体验收 | 构建提交不能保证失败保留整套旧产物；清理可能删除非管线文件。测试基础和编辑器解耦可保留。 |
| P1-A 提交 | 不通过整体验收 | R-03 迟到结果仍泄漏；R-04 不兼容/损坏输入仍被接受；R-05 回归测试能够未执行装箱而通过。 |
| 原六项完整目标 | 未完成 | Samples Lite/Full、从零 LLM 安装协议、发布 CI/真机证据与原生源码追溯等，主控手册明确留到后续。 |
| 开源发布签字 | 暂不签字 | 下述 P1 缺陷须闭环；原生源码/来源、安装与目标平台验证仍缺交付证据。这是工程验收决定，不是对许可证合法性的法律结论。 |

主控手册第 190–194、253–257 行已明确排除后续工作，因此不能将“两批阶段任务完成”表述为“原计划全部完成”。本报告分别审查阶段质量和完整范围，不把明确排除的工作伪装成这两次提交的新回归。

## 2. 独立验证及证据边界

环境：Unity 2022.3.62f3，Windows Editor，当前 Active Build Target 为 Android。Unity MCP 实例与项目一致；UnitySkills 8099 健康，自检可调用。

| 验证 | 本轮结果 | 能证明什么 |
|---|---|---|
| 本包两个测试程序集，EditMode | **41/41 通过，0 失败、0 跳过**，2.8216322 秒 | 当前宿主下这些断言通过。 |
| 相同程序集，PlayMode | **发现 0 项测试** | 不能宣称 PlayMode 通过；测试发现为空必须作为验收失败处理。 |
| R-03 阻塞 IO → 销毁 → 放行 | 销毁后队列有 1 个结果、1 个已创建 NativeArray、4096 字节 | 迟到结果泄漏可确定复现，探针内存随后已手动释放。 |
| 提交期间锁住第二个目标文件 | 抛 Sharing violation，第一文件 NEW、第二文件 OLD | 失败后出现混合版本。 |
| 目标目录放置无关 user-notes.txt | 被 CommitStagedOutput 删除 | 清理范围不基于产物所有权。 |
| 16 字节 0xAB 作为 LZ4 输入 | 直接 Decode=-1，Streamer 返回有效容器及 NativeArray | 解码失败未向上游传播。 |
| 清单 RGBA32/padding=8，配置 ASTC_4x4/padding=0 | 打 Error 日志，但 GetSpriteInfo=true | “明确失败”没有落实为控制流。 |
| 执行原 R-05 用例至断言前 | pending=1、usage=0；原断言仍通过 | 请求尚未装箱即获得绿灯。 |
| 官方 Sample.FindByPackage | 官方两个 importPath 均不匹配服务的目录筛选条件 | Package Manager 导入与自动化识别不兼容；未实际导入全量 Sample。 |
| 8099 verify_install | Embedded 核心程序集齐备，150 个 sasdata，ready=true | 当前宿主自检可用；不证明新工程 Git 安装或实际像素正确。 |

Leader 记录的 261/261 是宿主全套 EditMode 汇总，本包此次独立筛选得到 41 项。不得将 261 当成本包 261 个有效场景的覆盖证据；即使这 41 项全部为绿，下列反例仍成立。

本轮没有重新构建/运行 Windows Player、Android APK 真机，也没有从公网 Git URL 在全新宿主重装。已有 C2 记录仅作为交付方记录，不提升为 Owner 独立实测。未跑全量 Demo 的视觉或性能测试；不提供“无回归”“所有平台可用”结论。发现阻断项已足以拒绝当前交付；这些发布证据仍是返工后的复验门槛。

## 3. 必须整改的 Review Findings

优先级：P1 = 当前阶段验收阻断；P2 = 明确缺陷或交付缺口，仍须修复或书面约定延期。标注“实测”的内容均见证据 MD；标注“代码证据”的问题未伪称已跑 Player。

### CO-01 · P1 · R-03 销毁后迟到 NativeArray 无人释放

**归属：P1-A，已实测。**

位置：[AsyncPaddedStreamer.cs:70](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Runtime/DynamicAtlas/Scripts/AsyncPaddedStreamer.cs:70)、[Update:285](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Runtime/DynamicAtlas/Scripts/AsyncPaddedStreamer.cs:285)、[ResidentBytesStreamer.cs:134](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Runtime/DynamicAtlas/Scripts/ResidentBytesStreamer.cs:134)。

OnDestroy 只清空当时的结果队列；正在执行的生产者继续 Enqueue。新增的 Update 兜底依赖组件在销毁后继续被更新，这个前提不成立。用受控流阻塞 Open，确认 IO 已进入后销毁，再放行：销毁对象仍持有 1 个 4096 字节 NativeArray 结果。ResidentBytesStreamer 的任务也没有终止/交接协议，属于同类代码风险，尚未单独复现。

另一个未闭合路径：Async 的 NativeArray 在 Open/范围/短读校验之前分配，catch 返回 default 时没有 Dispose 已分配数组；Resident 在分配后解压抛异常也没有回收该局部数组。短读测试返回失败不等于资源已经释放。

**整改要求：** 明确每个缓冲区的唯一所有者，生产者退出或交接时保证恰好释放一次；销毁协议覆盖在途任务、队列、批次完成通知和异常路径。不能仅在 Enqueue 前加一次无同步的布尔检查，检查与销毁之间仍有竞态。

**重新验收：** 两种 Streamer 分别用可控闸门覆盖“排队前、IO 中、分配后、入队前、入队后”销毁；等待生产者终止后断言队列为空、Native 分配归零、回调次数符合约定，重复多轮无增长。

### CO-02 · P1 · 构建的整批提交并不原子，失败会混用新旧产物

**归属：P0，已实测。**

位置：[AtlasDataCompression.cs:147](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Editor/DynamicAtlas/AtlasDataCompression.cs:147)、[CommitStagedOutput:274](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Editor/DynamicAtlas/AtlasDataCompression.cs:274)。

暂存目录验证成功后逐文件 Replace，最后才替换总清单，没有批次回滚。锁住第二个目标文件时，第一文件已替换，第二文件失败而保持旧内容。最终总清单失败也会发生同类问题。单个文件原子替换不能保证整套 bin/txt/manifest 的一致性；catch 的“旧产物保持不变”是不实错误信息。

**整改要求：** 将全部产物、索引和旧产物清理纳入同一个可恢复提交协议，例如版本目录切换，或带完整备份及失败恢复的事务。明确处理临时文件、元文件、Android 派生产物与进程中断。

**重新验收：** 在第一个/中间/最后产物、总 manifest 替换和清理阶段分别注入异常；失败后整套旧版本哈希不变，或消费者只能访问到一套完整新版本；不得出现混合版本。

### CO-03 · P1 · 按扩展名清理会删除非管线文件

**归属：P0，已实测。**

位置：[AtlasDataCompression.cs:286](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Editor/DynamicAtlas/AtlasDataCompression.cs:286)、[AtlasBuildPreprocess.cs:81](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Editor/DynamicAtlas/AtlasBuildPreprocess.cs:81)。

目标目录内所有未出现在本次输出的 .txt/.sasdata 都会被删除，代码没有读取“上一版由本工具生成的文件集合”。在探针目录放入 user-notes.txt，成功提交后该文件消失。Android 清理也把指定目录内的所有匹配后缀当作管辖产物，属于同类静态风险。

**整改要求：** 保存并验证本工具上一次写入的明确文件列表；只能回收其中不再需要的条目，同时验证解析后的路径仍在声明的目标目录中。

**重新验收：** 混放用户 txt、其他工具的 sasdata/mp4、元文件及子目录；成功、失败、空源、改输出目录等路径均不得破坏非本工具产物。

### CO-04 · P1 · 不兼容清单仅记录日志，仍进入有效数据路径

**归属：P1-A，已实测。**

位置：[AtlasDataLoader.cs:79](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Runtime/DynamicAtlas/Scripts/AtlasDataLoader.cs:79)。

format/padding 不一致时只 LogError，之后继续缓存 manifest 并返回 SpriteInfo。实测配置 ASTC_4x4、padding=0，而清单 RGBA32、padding=8，GetSpriteInfo 仍为 true，length=16。此外 schemaVersion 没有验证；清单 LZ4 标志参与长度计算，实际解压仍取配置，二者可能不一致。缺压缩长度的条目被跳过但不推进偏移，后续条目可能指向前一份数据。

**整改要求：** 在缓存、分配和 IO 前一次性验证整个 manifest；不兼容版本/格式/布局/压缩参数或无法确定偏移的条目应使整份清单失败。若支持从文件参数解码，必须让索引、容器和解码器共享同一套已验证参数。

**重新验收：** 覆盖 format、padding、LZ4、schema、缺字段、非法/溢出长度与中间损坏条目；明确返回失败，不创建有效 SpriteInfo，不缓存半份 manifest，不继续分配。

### CO-05 · P1 · LZ4 解码错误被当作成功图像

**归属：原 R-04 未完成，P0/P1-A 宣称修复但仍存在；已实测。**

位置：[AsyncPaddedStreamer.cs:181](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Runtime/DynamicAtlas/Scripts/AsyncPaddedStreamer.cs:181)、[ResidentBytesStreamer.cs:303](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Runtime/DynamicAtlas/Scripts/ResidentBytesStreamer.cs:303)。

两种 Streamer 的 LZ4 分支均忽略 Decode 返回值。16 字节 0xAB 的输入在同一环境直接 Decode 返回 -1；Async 却产出 ContainerSize=4、Data.IsCreated=true 的正常结果。真实长度检查只能检测截断，不能替代内容有效性检查。Resident 的 source+offset unsafe 读取还需要补完整的请求范围校验，不能只验证 TotalFileSize。

**整改要求：** 验证解码字节数精确等于该条目期望长度，统一失败传播和 NativeArray/临时缓冲区释放；所有 unsafe 读取前完成有溢出保护的边界检查。

**重新验收：** 对两种 Streamer、两种容器分支覆盖垃圾 LZ4、错误输出长度、短读、负值、越界及溢出输入；不得返回成功纹理，不得泄漏。危险越界用例必须先保证有安全边界，避免直接在主工程触发原生崩溃。

### CO-06 · P1 · 构建头声明的纹理格式可能不等于真实字节格式

**归属：P1-A 新增 header 使现有缺口变成错误的格式声明；代码证据。**

位置：[AtlasDataCompression.cs:379](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Editor/DynamicAtlas/AtlasDataCompression.cs:379)、[原始字节读取:477](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Editor/DynamicAtlas/AtlasDataCompression.cs:477)。

header 写 cfg.GetPlatformTextureFormat()；输入只判断是否属于支持集合，然后读取 source.GetRawTextureData()，没有要求 source.format 等于目标格式，也没有转码。BC7 和 ASTC_4x4 都是 16 bytes/block，因此尺寸与文件长度校验可以全部通过，但 BC7 块不能作为 ASTC 块使用。

C2 记录“程序生成 BC7 源图并构建 Android”，证明构建与 APK 字节包装成功，不证明目标像素正确。此处没有独立重跑 Player，故只将“允许错误格式打包”作为代码结论，不声称某份 APK 已实测花屏。

**整改要求：** 输出前验证每个输入的真实 TextureFormat 与目标一致，或实施明确的格式转换；header 必须描述最终字节。

**重新验收：** 对不匹配格式拒绝构建且旧产物不变；匹配格式分别在 Windows 与 Android 验证像素/图像参考结果，而非只比较 APK 包装前后的文件字节。

### CO-07 · P1 · 回归用例存在未执行目标行为的假通过，PlayMode 覆盖为空

**归属：P0 测试架构 + P1-A 回归闭环，已实测。**

位置：[R05_CancelBeforePackReproTests.cs:59](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Tests/Editor/R05_CancelBeforePackReproTests.cs:59)、[R03_DestroyCleanupTests.cs:126](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Tests/Editor/R03_DestroyCleanupTests.cs:126)、[Runtime 测试 asmdef:10](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Tests/Runtime/CK.DynamicAtlas.Tests.Runtime.asmdef:10)。

R-05 在 EditMode 创建 MonoBehaviour 并依赖 StartCoroutine，yield 三次后只检查 usage==0。本轮执行原用例，最终断言前 pendingRequests=1，说明根本没有处理装箱；原断言仍通过。R-03 的迟到结果测试最后无条件 Assert.Pass，没有断言任务退出或资源释放。两个测试程序集均限定 Editor，实际 PlayMode 发现 0 项。

这不等于证明 R-05 回查释放实现必错；证明的是用来“验收其修复”的证据无效。

**整改要求：** 需要 Unity 生命周期的用例放入可运行的 PlayMode 程序集，或显式驱动被测调度器并证明关键分支已经执行。为 R-05 增加正常请求阳性对照、入队/处理/回调计数和释放断言；为 R-03 引入受控 IO 闸门。CI 必须对 total=0 报失败。

**重新验收：** 关闭/移除被测修复时相应用例必红，恢复修复必绿；R-05 必须观察到实际分配与回调后再验证释放。按本包程序集分别报告 EditMode、PlayMode、跳过项和覆盖边界。

### CO-08 · P2 · Sample 自动化不识别 Package Manager 的标准导入目录

**归属：P0 新编辑器服务，API 实测 + 代码证据。**

位置：[DynamicAtlasEditorService.cs:107](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Editor/DynamicAtlas/DynamicAtlasEditorService.cs:107)、[自定义导入路径:152](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Editor/DynamicAtlas/DynamicAtlasEditorService.cs:152)。

服务只匹配 /DynamicAtlasDemo/ 或 /PackerBenchmark/ 路径段。Unity 官方 Sample.FindByPackage 返回 Assets/Samples/CK Dynamic Atlas/0.1.0/Dynamic Atlas Demo 和 .../Packer Benchmark，均不含目标段。标准 UI 导入后，自动化可能仍判未导入，再复制到另一目录，产生重复 GUID/程序集冲突风险。该重复导入风险未实际触发，不冒充实测。

**整改及验收：** 优先复用 Unity Sample 元数据和导入 API，并兼容既有自定义路径。覆盖“UI 导入→REST 验证/导入”“REST 导入→UI 检测”、升级后多版本、不同渲染管线宿主；不重复复制，不把旧版场景当新版。

### CO-09 · P2 · Validate 仍接受会令运行时无效或停滞的配置

**归属：P1-A，已实测。**

位置：[DynamicAtlasConfig.cs:178](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Runtime/DynamicAtlas/Scripts/DynamicAtlasConfig.cs:178)、[AtlasManager.cs:170](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Runtime/DynamicAtlas/Scripts/AtlasManager.cs:170)。

实测 atlasSize=2、minContainerSize=3、maxConcurrentLoadTasks=0、lowWatermark=NaN 的组合通过 Validate。atlasSize 随后换算 4×4 block 会得到零尺寸；minContainerSize 没有 block/容器对齐要求；并发数为零使调度循环永不取请求；NaN 绕过水位大小比较。

**整改及验收：** 从实际块布局、容器、调度和水位算法推出合法范围，验证有限数、最小值、对齐与字段间关系。分别覆盖每项非法值，失败必须发生在创建资源和入队之前；也要覆盖合法边界，避免过度限制。

### CO-10 · P2 · 新建的配置快照缺少明确销毁责任

**归属：P0 引入，P1-A 生命周期整改未覆盖；代码证据。**

位置：[AtlasManager.cs:80](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Runtime/DynamicAtlas/Scripts/AtlasManager.cs:80)、[OnDestroy:725](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Runtime/DynamicAtlas/Scripts/AtlasManager.cs:725)。

Init 每次 Instantiate 一个 DynamicAtlasConfig ScriptableObject，Manager 不保存用于释放的所有权字段，OnDestroy 也未销毁它。即使后续卸载未使用资源可能清理，也不满足 Init/Destroy 的确定性资源生命周期；后台仍持有时更不能盲目立即 Destroy。

**整改及验收：** 优先使用普通不可变配置快照；若保留 ScriptableObject，应在所有后台消费者停止后由唯一所有者销毁。重复创建/销毁 Manager 验证快照及 Native/Texture 对象数量回到基线，并明确重复 Init 行为。

## 4. 已有成果可以保留的部分

这些是可保留的实现进展，不代表整个阶段已签收：

- 编辑器业务服务从 UnitySkills transport 中分离，Bridge 有独立 asmdef 和条件定义；当前宿主核心与 REST 自检正常。
- 生产构建钩子从 Sample 移到核心包，方向正确；暂存生成、逐条长度校验和错误中止比原流程完整，但提交阶段与清理所有权须整改。
- R-01 缓存时间初始化、R-02 配置注入和 Guillotiere 句柄 index/generation/kind 检查有相应测试通过，所审代码未发现本报告级别的新反例；不扩大为未测试边界的保证。
- 正式测试程序集、时钟/流接缝和基础 packer 契约测试已形成基础。
- README 最小示例、API 更正、第三方二进制哈希盘点及清除失效 BuildSettings 引用均有实际改动。

## 5. 对照原六项要求

| 原始目标 | 当前评估 | 待交付内容 |
|---|---|---|
| 具备开源条件 | 基础具备，尚不能完整签收 | Android .so 的来源/源码/NDK 构建与可复现说明；发布版本一致性；干净工程及目标平台证据。ThirdParty.md 已承认源码追溯缺失，记录缺失不等于解决缺失。 |
| 足够易用 | 部分改善 | 标准 Sample 导入兼容、真实 Quick Start、输入错误可操作提示、数据状态自检与实际运行验证。 |
| 足够模块化 | 核心/Bridge 分离进展明确 | 自动化与 Sample 仍有耦合路径；Native/配置/资源所有权须明确。更大模块重构只按原计划推进，不为通过本次 Review 临时扩大范围。 |
| Samples 精简/全量拆分 | 未交付 | package.json 仍只有 Dynamic Atlas Demo 与 Packer Benchmark。Benchmark 不是精简的 Dynamic Atlas 示例；原约 63 MiB/28,524 文件的 Demo Atlas 资源尚未按计划拆分。 |
| LLM 读 GitHub 一个文件安装配置测试 | 未交付完整闭环 | 现有 LLMEntrance.md 面向已具备宿主工具的工程；缺少从零安装、固定版本/来源、依赖与能力发现、幂等配置、验收输出和失败恢复协议及独立 E2E 证据。该文还宣称 MCP Ready，而 API.md 已说明项目专用 MCP tools 未实现，需统一。 |
| 足够的单元测试工具 | 有基础，不足以验收 | 修正假通过、增加实际 PlayMode、IO/解码/构建故障与资源生命周期覆盖；接入 CI，零发现/跳过不得当成功。 |

其它原计划遗留：R-06 重排失败恢复、完整句柄/取消生命周期、Sample run-all 的顺序完成语义、多个已打开场景的脏状态保护、发布与性能证据。它们不应继续消失在“全部完成”的表述中，须在后续任务清单保留。

文档一致性也需修正：Testing.md 第 59 行还说 R-04/R-05/R-07 使用 Ignore；package.json 为 0.1.0，而主控用 v0.2.0-p0/v0.2.1-p1a 组织交付。明确哪些是任务标签、哪些是可安装包版本，并让 README、CHANGELOG、测试说明与实际发布一致。

## 6. 返工任务与交付格式

先完成阶段质量返工，再补完整目标；不要用新增功能覆盖阻断缺陷。

| 任务 | 覆盖项 | 必须交付的验证 |
|---|---|---|
| FIX-A 生命周期及所有权 | CO-01、CO-10 | 双流闸门竞态、异常清理、重复 Init/Destroy；队列、NativeArray、Texture、快照数量证据。 |
| FIX-B 构建一致性与文件所有权 | CO-02、CO-03 | 多阶段故障注入、整套版本哈希、用户文件保护、Android 派生目录验证。 |
| FIX-C 数据协议与真实格式 | CO-04、CO-05、CO-06 | manifest 兼容矩阵、坏 LZ4/边界输入、匹配/不匹配 TextureFormat、平台像素验证。 |
| FIX-D 测试及入口 | CO-07、CO-08、CO-09 | 原用例假通过修正、红绿证据、非零 PlayMode、官方 Sample 互操作、配置边界。 |
| COMPLETE-E 原计划剩余范围 | W-05/W-06/W-07/W-09 等 | Lite/Full、LLM 单文件安装协议、源码追溯、CI、独立宿主及 Player/真机证据；依据原建议 MD 逐项验收。 |

每项返工必须提供：对应 CO 编号、提交 SHA、改动说明、实际运行命令/工具参数、测试数与失败/跳过数、日志或结果文件、仍未覆盖的边界。先证明原版本能复现失败，再证明修复后通过；不能再以无条件 Assert.Pass、零测试、只有构建退出码或截图代替行为断言。

## 7. Owner 复验门槛

1. CO-01 至 CO-07 全部关闭；CO-08 至 CO-10 修复，或由 Owner 明确书面接受延期及限制。
2. 本包 EditMode 与 PlayMode 各自有非零测试发现；本报告反例全部成为有效回归测试，失效实现能够使测试变红。
3. 在无 UnitySkills、无 Sample 的干净宿主验证核心安装/编译；再分别验证可选 Bridge、标准 UI Sample 与自动化导入。
4. 在明确的目标 SHA 与包版本上重跑 Windows、Android 构建及运行；验证实际图像和卸载资源行为。APK 字节一致只证明包装，不证明解码和渲染正确。
5. 原六项要求逐项给出“已通过/明确延期/不适用”及证据；原生追溯、Lite/Full 和 LLM E2E 不得标成已交付。
6. 更新 Leader 完成记录和文档，把本次推翻的“完整回收”“失败不动旧产物”“R-04 明确失败”等陈述改为与实现、证据一致。

**最终决定：拒绝当前整体交付，允许保留已完成的基础改动继续整改。下一轮 Owner 验收应针对新的固定提交重跑上述门槛，而不是只审阅返工说明。**
