# CK Dynamic Atlas — Contractor Owner 二次验收报告

日期：2026-09-17。验收提交：`bcc9d1ea4e03a8bd3d27127f58edc7b4d7f97f55`，包版本 0.2.0。比较基线：上轮验收的 `1220baa3968b3ce4f409d2e49e932af9d182aa84`。

**结论：仍不通过完整验收。** 本轮确认了部分修复，也独立发现版本提交、Android 路径、清单输入与 QuickStart 的阻断问题。交付文档中“CO-01～10 全闭环、达 RC 标准”的结论不能沿用为本次 Owner 签字。

**整改方向补充（用户确认）：降低复杂度和开发量，验收保持克制，必要时接受人工验收。** 优先删除多余机制、合并重复配置、修正不实承诺；不把本次设计审查变成新一轮架构建设或全自动测试工程。已知正确性问题仍须关闭，但关闭依据可以是必要的自动测试、人工实测或代码审查，按风险选择，详见第0.3～0.4节。

本轮只新增本报告及[实测证据](<D:/OpenSource/CK_DynamicAtlas/MD/03-验收与修复/2026-09-17-ContractorOwner二次验收实测证据.md>)，不修改工程功能。主工程测试带来的 EditorSettings 改动已按原始字节恢复。

后续收敛分析、固定问题主题与验收范围见[问题收敛跟踪表](<D:/OpenSource/CK_DynamicAtlas/MD/03-验收与修复/2026-09-17-问题收敛跟踪表.md>)；该补充基于本轮已有证据，不是新增一轮测试。

## 0. 下一修复版的确定范围与设计决定（用户确认，2026-09-17）

**下一版本先修复全部已知问题，不继续增加功能。** R17-01～10、对应CO未闭合项，以及本报告指出的Android清理边界和文档不实问题，均纳入本次修复；P1/P2只决定处理顺序，不作为默认延期理由。已有QuickStart要修到默认可用，不再扩展新Sample或自动化能力。

**图集输出收敛为固定目录、每次生成覆盖。本项目移除图集多版本管理，不继续修补或扩展该设计。** `.versions/<id>`、`.current`、历史代数保留、版本回收、活动版本切换、读者版本固定和运行时热更新均不属于下一版实现；有这些需求的下游自行扩展。包自身的发布版本号与manifest的schema/格式校验仍保留，它们不等于图集多版本管理。

### 0.1 固定输出与读取约定

- 每个数据集只维护一套当前产物，例如 `StreamingAssets/Atlas/{AtlasManifest.txt, <atlas>.txt, <atlas>.sasdata}` 与 `StreamingAssets/QuickStartAtlas/{AtlasManifest.txt, <atlas>.txt, <atlas>.sasdata}`。Full与Quick各自拥有索引，不再互相覆写根总表。
- Editor、Runtime、Sample统一从配置的数据集固定目录读取，不解析版本指针，不扫描或回退历史版本。Android二进制映射为 `SASManaged/<数据集>/<atlas>.sasdata.mp4`，文本继续通过平台适配的StreamingAssets读取接口访问。
- 成功生成覆盖本数据集的同名产物，并移除本工具上一轮生成但本轮不再需要的条目；仅操作有明确所有权的文件，不按扩展名扫描删除用户文件或其他数据集产物。
- 生成是离线/构建前操作；Editor入口在Play或进入Play期间拒绝生成。自定义调用方先停止使用并释放对应Loader/Manager，再生成并重新初始化。**不支持活跃加载期间覆盖图集，不实现热切换或跨代读者兼容。** 新Loader从固定路径读取新索引；不沿用上一轮缓存。
- 旧版本布局采用一次性重新生成迁移：停止运行，按说明清理已确认属于本工具的旧版本产物，重新生成固定布局。旧`.current`/`.versions`不再读取，也不应继续携带进新发布包；不要求自动迁移历史内容或保留运行时兼容层。

### 0.2 失败处理边界：保留基本可靠性，不重建版本系统

1. 覆盖前完成配置、所有输入与完整输出校验；可使用一次性临时文件/目录生成，结束后清理，不保留历史副本。校验或生成失败时不动现有正式产物。
2. 覆盖阶段遇到占用、权限、磁盘等IO错误，必须明确返回失败并中止Player构建，不宣称“旧产物完整不变”。**不要求跨文件事务回滚、进程中断后自动恢复旧图集，允许该次覆盖未完成，要求重新完整生成。**
3. 未完成输出不能被误报ready或当完整数据加载。采用最小的未完成标记或等价机制：覆盖前标为未完成，全部文件和本数据集索引成功写入后才标为完成；自检、加载入口和构建入口应拒绝未完成数据并提示重新生成。该状态只表示本次输出是否完整，不承载版本ID、历史或回滚。
4. 失败与清理均不得删除非本工具文件；重新完整生成后应正常恢复使用。正常manifest参数/长度校验、LZ4错误拒绝、unsafe边界与资源回收要求不降低。

**优先级声明：** 本节及下文更新后的修改要求，取代此前报告/计划中“任意提交失败必须自动保留可消费旧版本”“Loader活跃时切换版本”“多代保留/回滚”的验收要求。下文的缺陷描述与实测表保留为基线事实，不是要求继续实现版本系统。R17-01～03通过移除问题机制并验证固定覆盖流程闭环，不通过新增版本功能关闭。未开发的完整LLM安装协议、原生源码追溯等仍列后续交付队列，不借本次修复扩大开发范围，也不宣称原完整计划全部完成。

### 0.3 复杂度与开发量约束：纳入本次验收结论

详细代码依据见[过度设计与过拟合候选清单](D:/OpenSource/CK_DynamicAtlas/MD/03-验收与修复/2026-09-17-过度设计与过拟合候选清单.md)。本次结论吸收以下处理原则，**不把10项候选全部转换成必做重构或新增阻断项**：

| 候选 | 本次处理边界 |
|---|---|
| D01 无效装箱参数 | 优先删除或标明废弃；不为闲置参数新增算法选择功能。 |
| D02 多套配置及全局临时改写 | 随默认流程、固定目录修复收口必要参数；显式传参即可，不建配置框架。 |
| D03 Demo配置混入核心；D04 Runtime本地化；D06闲置SAS管线 | 可低成本移走、废弃或收缩职责；若涉及公开API迁移且不影响已知缺陷，本版不强制实施。 |
| D05 生产Runtime中的测试假流 | 复用现有测试工具，需要时移入测试层；不另建测试SDK，不为目录整洁发起大改。 |
| F01 测试绑定内部结构、假通过 | 对与已知缺陷有关的断言改验真实行为；不要求重写全部测试。 |
| F02 QuickStart过度依赖素材与限时重排 | 允许精简入门示例，把重排验证交给现有Full Demo或Tests；保留重排能力的验证，不新增演示系统。见R17-07。 |
| F03 自动化触发与通过混淆 | 明确仅为“已触发”，必要时收缩批量入口的验收承诺；不因此开发通用自动测试调度器。 |
| D07 双路IO重复逻辑 | 先修两路已知问题；不要求合并IO架构、重写装箱算法或重做性能基准体系。 |

选择实现时优先采用能修复问题、减少状态和维护面的最小改动。已有代码足够就不新增抽象，直接重新生成足够就不增加缓存/增量同步，清楚报错足够就不增加自动恢复。保留运行时重排、必要配置隔离、输入校验和资源所有权，不把“简化”变成隐瞒数据错误或取消已承诺平台支持。

### 0.4 克制验收：最少但有效的证据，允许人工完成

本节取代旧计划中“每个修复必须新增自动测试”“所有探针都必须产品化”“所有组合都要穷尽测试”的要求。**没有新增测试框架、公开诊断API、自动截图系统或新的CI流水线的验收义务。**

| 风险/场景 | 最小可接受证据 |
|---|---|
| 非法清单、unsafe范围、后台资源交接 | 复用现有测试和小型受控探针验证原反例与必要阳性路径；保留少量关键回归。时序问题不能只靠肉眼或等待几秒无报错。无需穷举线程交错或参数笛卡尔积。 |
| 固定覆盖失败、恢复、用户文件保护 | 代表性故障实测配合路径/清理代码审查；可人工制造占用后重生成，不要求故障注入平台。只有不同实现分支才补独立检查。 |
| 官方Sample导入、首次配置、QuickStart显示/释放、重复运行与共存 | 可人工按README走一次合并流程并记录结果；不要求为编辑器UI新增自动化。 |
| Windows/Android实际运行、图片显示、重排后显示正确 | 可由人工构建、运行及目视核对，附必要日志或截图；不要求像素级图像对比、录制工具或设备农场。Android环境缺失时交给有设备的人复验，标为待人工验收，不冒充通过。 |
| 无效参数、闲置代码、文案和配置边界整理 | 代码审查、受影响程序集编译及必要现有用例即可，不逐项新增测试。 |

人工验收是正式有效的关闭依据，不因采用人工方式要求之后再补一套自动化。记录只需：提交/环境、操作与预期、实际结果、验收人；失败或关键平台显示附必要证据，可直接填写现有跟踪表，不另造报告体系。后台竞态和unsafe安全检查仍需可观测的技术证据，可由人工运行现有探针取得。

局部修改只检查受影响路径；最终在固定SHA上集中跑一次现有本包测试及上述必要集成流程，不要求同一场景由Worker、Leader、Owner机械地各重跑一遍。Owner复核证据并抽查关键风险；有失败、新变更或证据矛盾时才扩大复验。一次操作可同时关闭多个关联编号，已移除机制无需继续维护其测试。

## 1. 本轮独立验收结果

| 项目 | 实际结果 | 验收边界 |
|---|---|---|
| 本包 EditMode（Editor + Runtime 程序集） | **39/39 通过**，0失败、0跳过 | 是39项，不是交付文档沿用的41项。 |
| 本包 PlayMode | **4/4 通过**，0失败、0跳过 | R-05 有实际队列消耗与阳性对照；R-03 仍缺关键资源断言。 |
| 无 UnitySkills、无 Full Demo/URP 的独立临时宿主 | 核心与 QuickStart 编译成功 | 本地 file: 安装；含QuickStart，未单独测试完全无Sample宿主，也不是公网Git安装。 |
| 原始 QuickStart 默认生成流程 | **失败** | BC7 输入与新宿主默认 DXT5 不一致，30张全部跳过。 |
| 调整临时宿主生成纹理为 DXT5 后，运行原 QuickStart | 判定1/2/3通过，**判定4失败** | 受控诊断前置条件，不能算默认安装成功。 |
| 独立宿主 Windows Player 构建 | **Succeeded，0 errors，CLI退出码0** | 启用核心生产构建钩子；匹配的DXT5输入。版本目录与指针确实被打包。 |
| 实际 Windows Player 运行 | 加载15/15，占用0.1318；释放后0.0879；**没有重排回调，最终FAIL** | Direct3D11/NVIDIA；未做参考像素比对或性能签字。 |
| 双流垃圾LZ4探针 | 均返回 size=0、无NativeArray | 上轮特定反例已修复。 |
| 上轮4类非法配置 | 均明确拒绝 | atlasSize=2、minContainerSize=3、并发数=0、水位NaN逐项验证。 |
| 真实PlayMode阻塞IO后销毁 | Async无残留；Resident残留1个错误结果、1个缓存项，未残留NativeArray | 只证明这组受控时序；成功入队与销毁的更窄竞态仍需协议修复。 |
| Android | **未跑APK/真机；代码发现阻断路径** | 不把Editor的Android Active Build Target当作Android运行通过。 |

环境为 Unity 2022.3.62f3。主工程验收开始时Git工作区干净；Unity MCP 与 UnitySkills 8099 均可用。期间另建唯一临时宿主，未修改主工程Sample导入副本。详细工具结果、探针代码、独立宿主驱动与日志摘录见证据MD。

## 2. 上轮 CO-01～10 状态更新

| 上轮编号 | 二次验收状态 | 说明 |
|---|---|---|
| CO-01 销毁及Native所有权 | **部分修复，不能关闭** | 异常Dispose和Async等待有改善；Resident停止检查与Enqueue未同步，销毁后还会写队列和缓存。见R17-05。 |
| CO-02 整批构建原子性 | **未关闭，并引入新回归** | 切指针后的失败清理会删当前版本；版本缓存不固定；Android resolver不可用。见R17-01～03。 |
| CO-03 非管线文件误删 | **原反例已修复，边界仍待补** | 实测根目录user-notes.txt保留；Android追踪清理边界判断还有问题，见附加事项。 |
| CO-04 清单严格失败 | **部分修复，不能关闭** | 正常格式/布局不匹配已拒绝；不可解析头、未知头、负尺寸/负长度仍接受。见R17-04。 |
| CO-05 解码与范围验证 | **解码错误反例已修复，范围未闭合** | 两种Streamer都拒绝0xAB垃圾LZ4；Resident仍缺负偏移及非LZ4完整边界验证。 |
| CO-06 真实格式一致性 | **错误标记已拦截，但整批失败语义不足** | 不匹配纹理被跳过；混合输入会发布缺条目的版本。见R17-09。 |
| CO-07 有效测试 | **R-05与非零PlayMode通过；整体未关闭** | R-03主断言仍只是Unity fake-null，未验证资源归零、线程退出或迟到回调。 |
| CO-08 官方Sample识别 | **未修复，已直接复现** | 官方Demo显示isImported=true，而服务返回null。见R17-08。 |
| CO-09 配置边界 | **本轮关闭上轮明确反例** | 四项逐项重测通过；不是对所有配置组合的穷尽保证。 |
| CO-10 配置快照释放 | **正常销毁路径基本通过** | 持有字段并Destroy，3轮PlayMode测试通过；完整后台退出顺序需随CO-01补证。 |

关闭依据须覆盖对应失败行为；仅说明“加了检查”或报告无关用例通过不足以关闭。能覆盖约定场景的人工验收/受控探针可以作为正式依据，不因其不是自动化而否定。

## 3. 阻断与返工 Findings

P1/P2表示处理顺序；按用户确认，下一修复版须修复全部列出问题，不默认延期P2。以下缺陷与证据描述对应本轮基线，修改及验收要求按第0节的固定目录覆盖方案执行。

### R17-01 · P1 · 切换指针后失败，会删除正在使用的新版本

**关联CO-02；确定复现，调用生产私有方法按Execute中的顺序组成探针。**

位置：[AtlasDataCompression.cs:139](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Editor/DynamicAtlas/AtlasDataCompression.cs:139)、[catch及清理:150](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Editor/DynamicAtlas/AtlasDataCompression.cs:150)、[CommitVersion:177](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Editor/DynamicAtlas/AtlasDataCompression.cs:177)。

Execute先CommitVersion切换.current并回收旧版本，然后写兼容根manifest。后者若被占用/无权限，catch无条件FailAndCleanupVersion删除新版本，却没有恢复指针。

在独立临时目录，锁住根AtlasManifest.txt后按该真实调用顺序执行：结果为.current内容“new”、new目录不存在、old目录仍在，ResolveCurrentVersionDir退回根目录，而不是old版本。这不是完整Execute的资产生成测试，故不虚称重跑了整条压缩；失败阶段本身调用的就是当前生产方法，控制流与Execute一致。

**修改要求：** 移除CommitVersion、版本指针及代数回收，改为校验完整输出后覆盖固定目录；各数据集索引写入自己的目录。覆盖IO失败按第0.2节标记未完成并中止，不增加备份版本或回滚系统。

**验收：** 新生成不产生.current/.versions。选一个代表性覆盖阶段IO失败（可人工锁文件），确认失败明确、构建中止、未完成数据不可用、用户文件保留；解锁后重新完整生成恢复。覆盖前校验失败不改正式产物。代码审查确认索引、数据与Android派生输出使用一致失败规则，独立分支才补测。取消“任何覆盖失败后仍须自动读取旧图集”的要求。

### R17-02 · P1 · Android版本指针绕过StreamingAssets抽象

**关联CO-02；代码证据，未执行Android原生内存或APK探针。**

位置：[AtlasDataLoader.cs:185](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Runtime/DynamicAtlas/Scripts/AtlasDataLoader.cs:185)、[Android转换:50](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Editor/DynamicAtlas/AtlasBuildPreprocess.cs:50)、[流文件路由:77](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Runtime/StreamingAssetStream/StreamingAssetStream.cs:77)。

ResolveVersionedAtlasDirectory直接对Application.streamingAssetsPath调用File.Exists、File.ReadAllText和Directory.Exists，没有Android分支。Android APK中的StreamingAssets并非普通目录；本仓库StreamingAssetFile已经为此使用AssetManager，但resolver没有使用它。

结果是运行时解析回退到Atlas/<name>，构建端却把sasdata复制到SASManaged/Atlas/.versions/<id>/<name>.sasdata.mp4。新清单本身也在版本目录；即使APK包含所有字节，生产者和消费者路径仍不一致，旧根目录有残留时还可能错误加载旧数据。

**修改要求：** 删除版本解析，统一固定目录的构建、文本与native流路径；文本读取使用现有平台适配接口，Android二进制按固定数据集路径映射SASManaged。不要把普通File/Directory API用于APK内资源探测。

**验收：** 干净Windows/Android输出均只有目标固定布局，生成与运行配置一致；Android真机能读取对应索引和Sprite并核对图像，不依赖旧版本目录或残留数据。不再验收版本指针兼容；历史版本目录“可被打包”的事实不构成保留它的理由。

### R17-03 · P1 · manifest缓存与数据文件没有绑定同一个版本

**关联CO-02；确定复现。**

位置：[AtlasDataLoader.cs:65](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Runtime/DynamicAtlas/Scripts/AtlasDataLoader.cs:65)、[Load路径:236](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Runtime/DynamicAtlas/Scripts/AtlasDataLoader.cs:236)。

_manifestCache仅以atlasName为键；Load每次重新解析.current。先读取A版本sprite=4×4使索引进入缓存，再把.current切到B（sprite=8×8），Load实际创建的IORequest指向.versions/b/atlas，但Width=4、Height=4、Length=16，仍来自A。

即使单次提交完全原子，现有Loader也会跨版本混用元数据和payload。不同Atlas首次加载时间还可能造成同一Loader中多代数据。

**修改要求：** 索引和数据使用同一个配置固定路径，去除版本感知缓存。明确先释放Loader/Manager、再覆盖生成、最后重新初始化的生命周期；不提供活跃读者的热更新支持。

**验收：** Editor在Play/进入Play时拒绝生成；停止并释放后，将同名Sprite改为不同尺寸/偏移，重新生成和新建Loader后读到正确新数据，无旧缓存、旧流句柄或版本路径残留。取消“已有Loader继续运行时跨版本切换”的要求。

### R17-04 · P1 · 非法manifest仍能产生负偏移，unsafe边界未封闭

**关联CO-04/05；解析层确定复现，危险unsafe调用仅代码审查。**

位置：[AtlasDataLoader.cs:87](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Runtime/DynamicAtlas/Scripts/AtlasDataLoader.cs:87)、[条目解析:144](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Runtime/DynamicAtlas/Scripts/AtlasDataLoader.cs:144)、[ResidentBytesStreamer.cs:332](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Runtime/DynamicAtlas/Scripts/ResidentBytesStreamer.cs:332)、[非LZ4分支:381](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Runtime/DynamicAtlas/Scripts/ResidentBytesStreamer.cs:381)。

本轮GetSpriteInfo矩阵：

| 输入 | 实际结果 |
|---|---|
| 可解析但format/padding/LZ4不匹配 | 返回false，修复有效 |
| #v2,2,not-format,not-padding,not-lz4 | **返回true** |
| #v99未知头 | **当作注释跳过并返回true** |
| 第一条压缩长度-16，第二条16 | **第二条Offset=-16并返回true** |
| Width=-4 | **返回true** |

TryParse失败没有令header失效；未知或残缺头未拒绝；压缩长度/尺寸缺少正值和溢出校验。Resident的LZ4范围检查只看offset+size是否大于源长度，负offset可绕过；非LZ4 MemCpy分支没有完整源/目的边界检查。不能把这种输入交给unsafe层。

**修改建议：** 完整解析后一次性验证manifest；严格区分“无头旧格式”和“有头但损坏/不支持”；检查每个数值、累计长度、重名、范围和上限。所有unsafe入口独立验证非负偏移、正长度、源界限、目标容量以及计算溢出。

**验收：** 上表全转为明确失败且不缓存，补合法旧格式阳性对照；两种Streamer、LZ4与raw分支都执行安全边界测试，不能直接用现有不安全实现去触发原生越界。

### R17-05 · P1 · Resident销毁协议仍有检查/入队竞态，测试不能证明无泄漏

**关联CO-01/07；部分实测、部分可确定的代码交错分析。**

位置：[ResidentBytesStreamer.cs:134](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Runtime/DynamicAtlas/Scripts/ResidentBytesStreamer.cs:134)、[生产者:274](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Runtime/DynamicAtlas/Scripts/ResidentBytesStreamer.cs:274)、[R03_LateIoResultPlayModeTests.cs:62](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Tests/PlayMode/R03_LateIoResultPlayModeTests.cs:62)。

成功生产者在Volatile.Read检查后直接Enqueue；OnDestroy可以恰好在两者之间置false并drain。Volatile保证标志可见，不保证“检查+交接”原子性。这种交错仍可把NativeArray投给已经销毁、不会再Update的组件。没有任务完成屏障或锁来排除此交错。

实际PlayMode受控Open闸门探针结果：Async等待约252ms后退出，队列和NativeArray为0；Resident立即销毁，放行IO后又向已销毁实例写入1个错误结果和1个缓存项。**本次Resident探针没有观察到NativeArray残留**，不能把代码分析说成已抓到该窄窗口泄漏；它直接证明了“销毁后不再写入、缓存清空、批次收尾”的描述不成立。

R-03新测试虽移入PlayMode，最终核心断言仍只是streamer==null，没有使用受控闸门，也没有断言线程退出、队列清空、Native资源或回调计数。把Assert.Pass换成Unity fake-null不能证明资源回收。

**修改建议：** 同步停止和所有权交接；停止后的任务自行完成资源/批次终结，不再写无消费者队列，不重新填充缓存。明确配置快照在最后一个后台使用者退出后的销毁责任。Async的主线程同步等待上限5秒也应评估卡顿，不应把超时当作线程已退出。

**验收：** 复用受控读取探针，复验Resident销毁后仍写队列/缓存的原反例并检查Async未回归；观察任务终结、资源归还及无销毁后业务回调。交接临界区由代码审查确认同步关系，正常/取消/异常路径按不同实现补最少必要检查，不穷举所有交错。保留关键行为回归，不要求专门开发资源监控框架或每次回退旧代码重演。

### R17-06 · P1 · QuickStart默认Windows流程不能生成数据

**新增Sample缺陷；独立干净宿主确定复现。**

位置：[QuickStartDataGenerator.cs:102](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Samples~/QuickStart/Editor/QuickStartDataGenerator.cs:102)、[DynamicAtlasConfig.cs:111](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Runtime/DynamicAtlas/Scripts/DynamicAtlasConfig.cs:111)、[QuickStartDemo.cs:77](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Samples~/QuickStart/QuickStartDemo.cs:77)。

Generator对Standalone固定BC7；新建配置默认standaloneTextureFormat=DXT5。核心格式检查正确拒绝这些不匹配输入，30张全部跳过，返回“没有可导出的图集纹理”。Demo还新建默认配置，而不是继承生成时配置，因此只改宿主Default为BC7也不能自动让Demo一致。

此外幂等跳过只比较PNG内容和textureType，未检查当前平台override/format；切换平台或修复导入设置后可能仍跳过需要重导入的资源。

**修改建议：** Generator与Demo共享明确的必要参数，根据它们导入并验证实际格式；使用Sample内共享常量或显式参数即可，不强制新增配置资产。若维护幂等跳过判断更复杂，允许每次重新设置并导入Sample自己生成的纹理；不覆盖用户不相关配置。

**验收：** 全新Standalone宿主按README步骤零手工修正即可通过；之后切Android再切回，生成与运行保持同一配置。根/包README推荐的格式也必须与默认值和真实管线一致。

### R17-07 · P2 · QuickStart自称确定性重排，实际负载不触发

**新增Sample缺陷；Editor和实际Windows Player均复现。**

位置：[QuickStartDemo.cs:120](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Samples~/QuickStart/QuickStartDemo.cs:120)、[TriggerRepackFill:168](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Samples~/QuickStart/QuickStartDemo.cs:168)。

当前内置PNG是16×16，padding=4。默认256图集初始15张占用0.1318；释放5张后0.0879；再加15张，总占用约0.2197，无法达到默认0.75高水位。实际水位协议还需要高水位曾触发后再降至低水位；单纯“再加载一批”并不保证进入该流程。

在临时宿主预先把输入改为匹配DXT5后，原Demo在Editor和实际Player均判定1/2/3为true，等10秒后判定4=false，最终FAIL。没有改动Sample源码来得到这个结果。

**修改建议：** 优先将QuickStart收敛为初始化、加载、显示和释放；重排沿用现有Full Demo或Tests验证，同步更正README与PASS文案，无需为保持“四项”新增复杂负载生成。若保留QuickStart重排，则使用匹配素材尺寸的负载/阈值/释放顺序。两种方案都需在重复运行前重置状态、释放上一轮Manager/Sprite。

**验收：** QuickStart首次及再次运行按其真实声明通过；重排在保留的现有入口至少验证一次触发完成、已有Sprite显示正确，可人工操作并记录。只有演示职责迁移且重排另有有效证据，才按“示例简化”关闭；不能只删除失败判定、把超时改成成功。无需两套示例重复证明同一能力。

### R17-08 · P2 · 官方Sample导入识别仍使用错误名字

**关联CO-08；确定复现，已导入真实Demo。**

位置：[DynamicAtlasEditorService.cs:109](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Editor/DynamicAtlas/DynamicAtlasEditorService.cs:109)。

新增officialSegment仍使用sample.SampleDir（DynamicAtlasDemo），官方路径使用displayName（Dynamic Atlas Demo）。本轮Unity Sample API返回Demo.isImported=true，路径Assets/Samples/CK Dynamic Atlas/0.2.0/Dynamic Atlas Demo；服务FindImportedScenePath返回null。新增分支只是更长的错误路径，没有修到根因。

**修改建议及验收：** 直接使用官方Sample元数据/导入路径，兼容旧自定义路径；UI导入后REST应识别alreadyImported并打开同一场景，不能重复复制。QuickStart目前也没有MapSample路由，应在LLM接入工作中明确支持或明确报不支持，不能默认为Full Demo。

### R17-09 · P2 · 不匹配格式被静默剔除，混合输入仍能发布缺失版本

**关联CO-06；代码证据。**

位置：[AtlasDataCompression.cs:417](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Editor/DynamicAtlas/AtlasDataCompression.cs:417)。

格式不符只Warning+continue。一组输入中如果既有正确格式也有错误格式，构建会为剩余条目生成新manifest并激活该版本，缺失条目没有以整批失败反馈。旧版本有该Sprite，新版本就会消失；Stage校验只核验已经写出的条目，无法发现被静默剔除的输入。

**修改要求及验收：** 所有待生成输入须通过完整性与格式校验，错误项给出明确列表，不能静默剔除后报告成功。混合两种不兼容格式时，在覆盖前拒绝整次生成并保持正式产物不变；不引入版本指针，也不为此次修复增加可配置的静默排除功能。不能只测“所有输入都错”路径。

### R17-10 · P2 · QuickStart与Full Demo仍共享并覆盖根manifest

**W-05共存条件；代码证据与临时宿主生成产物。**

位置：[QuickStartDataGenerator.cs:45](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Samples~/QuickStart/Editor/QuickStartDataGenerator.cs:45)、[AtlasDataCompression.cs:143](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Editor/DynamicAtlas/AtlasDataCompression.cs:143)、[Full Demo读取:179](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Samples~/DynamicAtlasDemo/Test/AtlasManagerTest.cs:179)。

QuickStart临时更改图集输出目录，但不更改manifestFileName。Execute仍覆写StreamingAssets根AtlasManifest.txt。Full Demo仍硬编码读取这个根文件，因此生成QuickStart后，Full Demo枚举到qs_*却继续按自己的Atlas路径查找。此外Full Demo同一方法还直接读取Atlas/<name>.txt，未解析版本目录；即使只生成Full数据，也可能继续使用旧根目录索引或找不到新索引。Sample README“数据目录隔离、互不覆盖”的声明不完整；将根manifest加入gitignore不会解决运行期覆盖。

**修改要求及验收：** 每个数据集固定目录中保存自己的总索引；Full Demo、QuickStart及其他消费者都按各自配置读取，不再依赖共享根索引或版本目录。导入并生成Full→Quick、Quick→Full两种顺序，两个Sample都能读取各自产物；重复覆盖其中一个不得改变另一个的数据/索引，不增加“版本化总索引”。

## 4. 其他需要保留的事项

- **Android文件清理边界：** [AtlasBuildPreprocess.cs:101](D:/OpenSource/CK_DynamicAtlas/Packages/com.ck.dynamicatlas/Editor/DynamicAtlas/AtlasBuildPreprocess.cs:101) 的StartsWith(fullManaged)没有目录分隔符边界，SASManagedBackup与SASManaged也会匹配。应对规范化路径做真正的目录包含验证，同时明确追踪文件损坏/迁移的处理；本轮未用实际目录执行删除探针。
- **修复文档与事实不一致：** 交付报告仍写41项、CO-08完成、QuickStart完整PASS。本轮以39+4实际结果及新增反例为准。关键输入/资源反例保留少量有效回归；发布失败、官方Sample和QuickStart可按第0.4节人工验收，不要求把所有一次性探针改造成长期自动化。
- **源码与LLM目标仍未完成：** 原生.so源码/构建追溯、完整从零LLM安装协议、公网固定版本安装与CI/真机发布证据仍缺。不能把这些称作仅剩两项人工审核。

## 5. 原六项目标二次评估

| 目标 | 本轮更新 |
|---|---|
| 开源条件 | 包版本统一到0.2.0，独立宿主与Windows构建有进展；发布阻断缺陷、Android验证、原生来源/源码仍未闭环。 |
| 易用性 | 默认QuickStart在全新Windows宿主失败，需先解决配置一致性；错误清单与官方导入识别也影响首次接入。 |
| 模块化 | 核心与可选UnitySkills隔离得到独立宿主编译支持；重复版本解析已产生跨平台与缓存不一致。按用户决定移除版本管理，Editor/Runtime/Sample统一固定数据集路径与完成状态。 |
| Samples精简/全量 | **已实际新增精简档**：QuickStart仅72个文件、34,855字节（含脚本/meta），30张PNG约5KB，不依赖Full素材。资源减量成立；运行闭环及共存尚未通过。 |
| LLM一文件安装配置测试 | 未交付完整E2E；现有LLMEntrance面向已有工具宿主。QuickStart自动化路由、首次配置与可机读失败状态仍需补齐。 |
| 单元测试工具 | 已有39 EditMode+4 PlayMode与流/时钟替身；R-05改进有效。工具规模已不宜继续无目的扩张，优先修正关键行为断言；固定覆盖、平台读取与示例流程按第0.4节选择自动或人工验证，不再维护已取消的版本事务测试。 |

## 6. 下一修复版的执行顺序与复验门槛

全部批次属于同一修复版，内部可分批验证，最终须全部完成；不能以P2或“后续优化”为由留下本轮已知缺陷。

1. **移除版本设计，收敛覆盖输出：** R17-01、02、03、10及Android清理边界。执行第0节：固定目录、各自索引、离线覆盖、完成状态和平台一致读取；删除版本指针、历史保留、热更新及兼容回退逻辑。
2. **输入与资源安全：** R17-04、05、09。把manifest完整性、unsafe边界、所有权交接和失败通知做成可断言的契约。
3. **首次接入闭环：** R17-06、07、08。用全新宿主执行实际README路径，包含官方导入、默认生成、运行、重复运行及两个Sample共存。
4. **必要回归：** 按第0.4节复用现有测试，只补能检出关键输入/资源问题的少量行为用例；其余可用人工记录或代码审查关闭。测试结果据实报告，零发现/跳过不算通过；不规定新增测试数量，不要求逐条新增自动化。
5. **修复版发布复验：** 固定新SHA，集中完成一次必要验证：现有本包测试、独立宿主默认流程、Windows构建运行、Android真机图片与加载检查。集成流程可人工完成并合并覆盖多个问题；环境不足的项明确交接人工复验，Owner不假签通过，也不要求先开发自动化。原六项中尚未开发的新能力继续单列后续交付；修复版通过不等于原完整计划完成。

**本轮决定：不签收当前基线的RC/完整交付；接受已验证的局部进展。下一版以更少的机制和最小必要开发关闭已知问题，按风险采用自动测试、人工验收与代码审查；不以架构扩张、测试数量或全自动化作为签收门槛。**
