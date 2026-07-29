# 架构

[English](ARCHITECTURE.md)

## 概览

CK Dynamic Atlas 是一个 Unity 运行时纹理图集系统，设计目标为零 GC 流式加载、可插拔装箱算法、自动碎片恢复。由**离线管线**（编辑器期压缩）与**运行时管线**（流式加载、打包、重排）组成。

## 全链路

```mermaid
graph TB
    subgraph Offline["离线管线 (Editor)"]
        A[源 PNG<br/>Assets/Atlas/] --> B[CustomTextureImporter<br/>分平台 DXT5/ASTC 覆盖]
        B --> C[AtlasDataCompression<br/>块填充 + LZ4 编码]
        C --> D[.sasdata + .txt 清单<br/>StreamingAssets/Atlas/]
        D --> E{构建目标}
        E -->|Android| F[AtlasBuildPreprocess<br/>改名 .mp4<br/>移至 SASManaged/]
        E -->|Standalone/iOS| G[保留 .sasdata<br/>在 StreamingAssets]
    end

    subgraph Runtime["运行时管线"]
        H[AtlasManager<br/>调度器] --> I[AtlasDataLoader<br/>清单解析 + 纹理池]
        I --> J{图集大小 < 阈值?}
        J -->|是| K[ResidentBytesStreamer<br/>整图集内存缓存<br/>单飞 + LRU]
        J -->|否| L[AsyncPaddedStreamer<br/>IO 线程 + LZ4 解码<br/>块填充组装]
        K --> M[Texture2D 容器<br/>从池取]
        L --> M
        M --> N[AtlasPacker<br/>IBinPacker 后端]
        N --> O[CommandBuffer<br/>批量 GPU 拷贝]
        O --> P[运行时图集<br/>4096×4096 Texture2D]
        P --> Q[IDynamicAtlasHandler<br/>OnDataLoaded rect]
    end

    subgraph Repack["重排管线 (水位驱动)"]
        R[触及高水位] --> S[低水位 + IO 稳定]
        S --> T[PrepareRepackPlan<br/>两阶段提交]
        T --> U[CommandBuffer<br/>异步分帧拷贝]
        U --> V[CommitRepack<br/>交换图集纹理]
        V --> W[OnDataRepacked<br/>所有 Sprite 新 rect]
    end

    D -.->|运行时加载| I
    P -.->|占用监控| R
```

## 模块职责

### 运行时程序集

| 程序集 | 命名空间 | 职责 |
|--------|----------|------|
| `DynamicAtlas.Runtime` | `CK.DynamicAtlas.Runtime` | 核心调度（`AtlasManager`）、数据加载（`AtlasDataLoader`）、流式（`AsyncPaddedStreamer`、`ResidentBytesStreamer`）、配置（`DynamicAtlasConfig`）、公开门面（`DynamicAtlas`） |
| `RuntimePacker` | `CK.RuntimePacker` | 装箱算法（`IBinPacker`、`GuillotierePacker`、`RectPacker`）— Burst 编译，零 GC |
| `SAS.Runtime` | `CK.StreamingAssetStream` | 跨平台 StreamingAssets 流抽象（`StreamingAssetStream`）— FileStream（Standalone/iOS）/ 原生 AAssetManager（Android） |
| `Helper.Runtime` | `CK.Helper` | 工具类（`StreamingAssetFile` 清单读取、`Logger` 设备日志） |

### 编辑器程序集

| 程序集 | 命名空间 | 职责 |
|--------|----------|------|
| `DynamicAtlas.Editor` | `CK.DynamicAtlas.Editor` | 离线压缩（`AtlasDataCompression`）、构建预处理（`AtlasBuildPreprocess`）、配置菜单（`DynamicAtlasConfigMenu`） |
| `SAS.Editor` | `CK.StreamingAssetStream.Editor` | SAS 数据构建器（`SASDataBuilder`）— Android `.mp4` 转换 |

## 可插拔点

### 1. IBinPacker（打包器后端）

```csharp
public interface IBinPacker : IDisposable
{
    bool Allocate(int width, int height, out int x, out int y, out uint allocId);
    int AllocateBatch(NativeArray<int2> sizes, NativeArray<int2> outPositions, NativeArray<uint> outAllocIds);
    void Free(uint allocId);
    void FreeAll();
    float GetActualUsagePercentage();
    float GetEstimatedUsage();
}
```

两个内置后端：

- **GuillotierePacker**：缓存行对齐（32B 节点）、24 位世代校验（ABA 安全）、3 桶空闲链表、无分支 SIMD 扫描、脏标记 O(1) 水位查询。通用场景首选。
- **RectPacker**：位图（每 4×4 块 1 bit）、跳表加速行扫描、分级最低 Y 追踪。小图高频插拔场景首选。

**添加自定义后端**：实现 `IBinPacker`，在 `AtlasPacker.CreateNewPackerInstance()` 注册。

### 2. IDynamicAtlasHandler（数据回调）

```csharp
public interface IDynamicAtlasHandler
{
    void OnDataLoaded(string atlasName, string spriteName, Texture2D atlas, Rect pixelRect);
    void OnDataRepacked(string atlasName, string spriteName, Texture2D newAtlas, Rect newPixelRect);
    void OnDataReleased(string atlasName, string spriteName);
}
```

加载/重排后接收像素 rect。通常用于创建 `Sprite` 实例并管理引用计数（参考 `Samples~/TestScenes/SpriteAssetCache`）。

### 3. DynamicAtlasConfig（配置注入）

所有硬编码参数外置到 ScriptableObject。通过 `AtlasManager.Init(config)` 注入，或 `DynamicAtlasConfig.OverrideDefault(config)` 用于测试。

## 关键设计决策

### 零 GC 纪律

- `AtlasKey`：预计算哈希码，`IEquatable<AtlasKey>`，热路径无字符串比较
- `LoadSortItem`：`IComparable<LoadSortItem>` 零分配排序（无委托闭包）
- `AssemblyTask`：直接实现 `IPackRequest`，消除 lambda 闭包
- `AtlasStateDatabase.FillRepackElements`：手写循环，无 LINQ
- `ResidentBytesStreamer`：`ArrayPool<byte>` 复用解压缓冲

### 4×4 块压缩假设

所有 padding/偏移数学假设 `blockSize=4, bytesPerBlock=16`（DXT5/ASTC_4x4/BC7/ETC2）。`DynamicAtlasConfig.ValidateBlockCompressionConfig()` 在 `AtlasManager.Init` 强制校验。ASTC 6×6/8×8 会校验失败并给出明确错误。

### 两阶段重排事务

1. **准备**：`PrepareRepackPlan(elements)` — 在*新* packer 实例中分配所有元素，按面积降序排序，返回含分配结果的 `RepackPlan`
2. **提交**：`CommitRepack()` — 销毁旧 packer，换入新 packer，交换图集纹理
3. **回滚**：`AbortRepack()` — 销毁待提交 packer，保留旧状态

**不变量**：重排期间 record 被删除（如调用 `UnloadRegion`），`SwapAndNotify` 检测到 record 缺失并调用 `Free(NewAllocId)` 防泄漏。**重构时勿破坏此不变量。**

### Android `.mp4` 防压缩

Unity 的 APK 打包器会压缩未知二进制文件。`.mp4` 后缀绕过压缩，允许直接 `AAssetManager` 访问，避免解压开销。`AtlasBuildPreprocess`（Editor）在 Android 构建时将 `.sasdata` → `.sasdata.mp4` 并移至 `SASManaged/`。

### 驻留阈值策略

小于 `residentThresholdBytes`（默认 5MB）的图集整体加载进内存（`ResidentBytesStreamer`），消除逐 Sprite IO。更大的图集使用 `AsyncPaddedStreamer` 逐 Sprite 偏移读取。

**单飞模式**：同一图集的并发请求通过 `ConcurrentDictionary<string, Task<byte[]>>` 共享一个 `Task<byte[]>`，防止缓存穿透。

### 水位语义（后端相关）

- **Guillotiere**：`GetEstimatedUsage = 1 - maxFreeBlock / totalArea`（悲观，单块最大空闲）
- **RectPacker**：`GetEstimatedUsage = (actualUsed + deadSpace) / totalArea`（死区 = 最大连续空闲 < 阈值的行）

**含义**：切换后端需要重新调整 `highWatermark`/`lowWatermark`。已在 README 配置表中注明。

## 扩展指南

### 自定义打包器后端

1. 在 struct 中实现 `IBinPacker`（Burst 兼容）
2. 在 `PackerBackend` 枚举中添加值
3. 在 `AtlasPacker.CreateNewPackerInstance()` 注册
4. 在 `Tests/Editor/PackerTests.cs` 添加参数化测试（`[TestFixture(YourBackend)]`）

### 自定义 Handler

实现 `IDynamicAtlasHandler` 并赋值给 `AtlasManager.Handler`（强制单赋值）。参考 `Samples~/TestScenes/SpriteAssetCache` 的引用计数缓存实现。

### 自定义 Streamer

`AsyncPaddedStreamer` 和 `ResidentBytesStreamer` 当前未基于接口。添加自定义 streamer：

1. 创建新的 `MonoBehaviour` 实现 `ProcessBatch(List<IORequest>, Action<int,int,NativeArray<byte>>, Action)`
2. 注入 `AtlasDataLoader` 构造函数（需要小幅重构 — 如有需求请提 issue）

## 路线图

- [ ] 基于接口的 streamer 注入（`IAtlasStreamer`）
- [ ] iOS 真机验证
- [ ] 增量构建预处理（跳过未变更图集）
- [ ] 带 fixture 数据的 PlayMode 测试（加载/卸载/重排生命周期）
- [ ] CI 流水线（Unity Test Framework + GitHub Actions）
- [ ] WebGL 支持调研（单线程、IndexedDB 存储）

## 参考

- [Guillotiere 装箱算法](https://github.com/TeamHypersomnia/rectpack2D)（GuillotierePacker 灵感来源）
- [K4os.Compression.LZ4](https://github.com/MiloszKrajewski/K4os.Compression.LZ4)（LZ4 编解码）
- [Unity Burst 编译器](https://docs.unity3d.com/Packages/com.unity.burst@1.8/manual/index.html)
