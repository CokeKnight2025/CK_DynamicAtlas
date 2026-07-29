# CK Dynamic Atlas

Unity 运行时动态图集框架：零 GC 流式加载、双可插拔打包后端、两阶段重排事务。

[English](README.md)

## 核心特性

- **零 GC 运行时**：预计算哈希键、`IComparable` 排序、无闭包回调、热路径无 LINQ
- **双可插拔打包器**：Guillotiere（缓存行对齐 + 24 位世代校验）与 RectGrid（位图 + 跳表）— 均经 Burst SIMD 优化
- **两阶段重排**：`PrepareRepackPlan → CommitRepack/AbortRepack`，CommandBuffer GPU 提交 + 异常回滚
- **LZ4 压缩**：块填充二进制格式（`.sasdata`）+ 逐 Sprite 偏移清单
- **多平台流式加载**：FileStream（Standalone/iOS）与原生 AAssetManager（Android，`.mp4` 防压缩）
- **驻留缓存**：小图集整体驻留内存，单飞模式 + LRU 淘汰
- **纹理池化**：可复用容器纹理，支持按尺寸分桶配置
- **水位驱动重排**：高/低水位自动触发异步重排，加载队列延迟挂起

## 快速上手

### 1. 安装

通过 Unity Package Manager → 从 git URL 或本地路径添加包：

```
https://github.com/your-org/com.ck.dynamicatlas.git
```

### 2. 压缩图集数据

1. 将源纹理（PNG）放入 `Assets/Atlas/<图集名>/`
2. 运行 **Tools → CK → DynamicAtlas → Compress Atlas Data (Fast GPU)**
3. 自动生成 `StreamingAssets/Atlas/<图集名>.sasdata` + `<图集名>.txt`

### 3. 创建配置

运行 **Tools → CK → DynamicAtlas → Create Default Config** 生成 `Assets/Resources/DynamicAtlasConfig.asset`。

### 4. 代码调用

```csharp
using CK.DynamicAtlas.Runtime;

// 方式 A：静态门面（最简单）
DynamicAtlas.EnsureRegionLoaded("MyAtlas", "icon_sword", success =>
{
    if (success)
    {
        var atlas = DynamicAtlas.GetRuntimeAtlas();
        // 通过 IDynamicAtlasHandler 提供的 rect 创建 Sprite
    }
});

// 方式 B：手动 AtlasManager（精细控制）
var manager = gameObject.AddComponent<AtlasManager>();
manager.Init(DynamicAtlasConfig.Default);
manager.Handler = new MyHandler(); // 实现 IDynamicAtlasHandler
manager.EnsureRegionLoaded("MyAtlas", "icon_sword", OnLoaded);
```

### 5. 实现 Handler

```csharp
public class MyHandler : IDynamicAtlasHandler
{
    public void OnDataLoaded(string atlasName, string spriteName, Texture2D atlas, Rect pixelRect)
    {
        var sprite = Sprite.Create(atlas, pixelRect, new Vector2(0.5f, 0.5f), 100f);
        // 使用 sprite...
    }

    public void OnDataRepacked(string atlasName, string spriteName, Texture2D newAtlas, Rect newPixelRect)
    {
        // 重排后用新 rect 重建 sprite
    }

    public void OnDataReleased(string atlasName, string spriteName) { }
}
```

## 配置说明

| 分组 | 键 | 默认值 | 说明 |
|------|-----|--------|------|
| **Core** | `atlasSize` | 4096 | 运行时图集纹理尺寸（正方形） |
| | `paddingPixels` | 4 | 每个 Sprite 四周的 Padding 像素数（必须是 4 的倍数） |
| **Packing** | `backend` | Guillotiere | 打包器后端（Guillotiere / RectGrid） |
| **Load Queue** | `maxConcurrentLoadTasks` | 50 | 最大并发加载任务数 |
| **Streaming** | `useLZ4Compression` | true | 启用 LZ4 压缩 |
| | `residentThresholdBytes` | 5MB | 小于此值的图集整体驻留内存 |
| **Memory** | `texturePoolSizes` | [64,128,256,512] | 容器纹理池尺寸分桶 |
| **Repack** | `highWatermark` | 0.75 | 占用超过此比例触发高水位 |
| | `lowWatermark` | 0.25 | 占用低于此比例触发异步重排 |
| **Platform** | `standaloneTextureFormat` | DXT5 | PC 平台纹理格式 |
| | `mobileTextureFormat` | ASTC_4x4 | 移动平台纹理格式 |

## 平台支持

| 平台 | 状态 | 说明 |
|------|------|------|
| Windows / macOS / Linux (Standalone) | ✅ 支持 | FileStream + DXT5 |
| Android | ✅ 支持 | 原生 AAssetManager + ASTC_4x4，`.mp4` 防压缩 |
| iOS | ⚠️ 未验证 | 理论上走 FileStream（同 Standalone），但尚未真机验证 |
| WebGL | ❌ 不支持 | 无线程、无原生文件访问 |

## 性能

来自 `Samples~/Benchmark` 的基准数据（4096×4096 图集，50000 次插拔操作）：

| 后端 | 分配 (μs/次) | 释放 (μs/次) | 峰值利用率 |
|------|-------------|-------------|-----------|
| Guillotiere | ~0.8 | ~0.5 | 94.2% |
| RectGrid | ~1.2 | ~0.3 | 91.7% |

*在你的工程中运行 `Samples~/Benchmark/Benchmark.unity` 可复现。*

## 示例

通过 Package Manager → CK Dynamic Atlas → Samples 导入：

- **Benchmark**：打包器后端性能对比（含重叠校验）
- **Comparison**：动态图集 vs 传统 SpriteAtlas 侧对比
- **TestScenes**：完整测试套件（空间/时间局部性、生命周期、异步重排、边界工况）

## 许可证

[木兰宽松许可证 v2](LICENSE) — 详见 [LICENSE](LICENSE)。

第三方资源（Kenney 游戏素材）为 CC0 — 详见 [THIRD-PARTY-NOTICES](THIRD-PARTY-NOTICES.md)。
