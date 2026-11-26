# 用自己的第一张图接入

这个练习在一个空白 Unity 2022.3 工程里只需要 CK Dynamic Atlas 和一张 PNG。我们让背包和商店共享金币图标，关闭背包后保留商店，再重排一次，最后关闭商店释放区域。

## 生成 ui/icon_coin

1. 选择 Windows Standalone 构建目标，把一张可辨认的 **64×64** PNG 放在 `Assets/Atlas/ui/icon_coin.png`。目录名 `ui` 是 atlasName，文件名 `icon_coin` 是 spriteName。
2. 在该纹理的 Inspector 中选择 **Default**，关闭 **Generate Mip Maps**，在 Standalone 平台页启用 **Override**，选择 **DXT5**（RGBA Compressed DXT5），点击 **Apply**。Read/Write 可保持关闭。使用默认配置即可。
3. 在编辑模式执行 **Tools → CK → DynamicAtlas → Compress Atlas Data (Fast GPU)**。检查 `Assets/StreamingAssets/Atlas/AtlasManifest.txt` 里有 `ui`，同目录的 `ui.txt` 有 `icon_coin,64,64` 开头的记录，`ui.sasdata` 有内容。这一步可直接在 Editor 里使用，构建预处理开关只用于自动化 Player 构建。

## 在两个视图显示同一区域

创建一个带正交相机的空场景。建一个空对象，添加下面的 `CoinViews.cs`。在它下面建两个带 SpriteRenderer 的子对象，放在相机前方，分别设置 x 为 -1 和 1，拖到 Backpack、Shop 两个字段。进入 Play 应看到两枚金币。

```csharp
using CK.DynamicAtlas.Runtime;
using UnityEngine;

[RequireComponent(typeof(AtlasManager))]
public sealed class CoinViews : MonoBehaviour, IDynamicAtlasHandler
{
    public SpriteRenderer backpack;
    public SpriteRenderer shop;
    private AtlasManager manager;
    private Sprite coin;

    private void Start()
    {
        manager = GetComponent<AtlasManager>();
        manager.Init(DynamicAtlasConfig.Default);
        manager.Handler = this;
        manager.EnsureRegionLoaded("ui", "icon_coin", ok =>
        {
            if (!ok) Debug.LogError("无法加载 ui/icon_coin，请检查生成的清单与平台格式。");
        });
    }

    public void OnDataLoaded(string atlas, string name, Texture2D texture, Rect rect)
        => Display(texture, rect);

    public void OnDataRepacked(string atlas, string name, Texture2D texture, Rect rect)
        => Display(texture, rect);

    private void Display(Texture2D texture, Rect rect)
    {
        var old = coin;
        coin = Sprite.Create(texture, rect, new Vector2(0.5f, 0.5f),
            DynamicAtlasConfig.Default.defaultPixelsPerUnit);
        if (backpack != null) backpack.sprite = coin;
        if (shop != null) shop.sprite = coin;
        if (old != null) Destroy(old);
    }

    [ContextMenu("Close Backpack")]
    public void CloseBackpack() => Close(ref backpack);

    [ContextMenu("Repack")]
    public void Repack() => manager.RepackImmediate();

    [ContextMenu("Close Shop")]
    public void CloseShop() => Close(ref shop);

    private void Close(ref SpriteRenderer view)
    {
        if (view == null) return;
        view.sprite = null;
        view = null;
        if (backpack == null && shop == null) manager.UnloadRegion("ui", "icon_coin");
    }

    public void OnDataReleased(string atlas, string name)
    {
        if (coin != null) Destroy(coin);
        coin = null;
    }

    private void OnDestroy()
    {
        if (coin != null) Destroy(coin);
    }
}
```

在 Play 模式从 CoinViews 的组件菜单依次执行 **Close Backpack → Repack → Close Shop**。背包先变空，商店继续显示；重排后商店改为使用新图集上的 Sprite；关闭商店后区域被回收。示例让专用 Manager 与两个子视图随同一宿主销毁。

## 在业务里谁负责释放

- **AtlasManager** 按 `(atlasName, spriteName)` 管理物理区域。同一键重复加载会复用区域，命中缓存时成功回调可以同步执行。调用 `UnloadRegion` 会释放该区域或取消仍在进行的加载。
- **视图所有者** 管理谁还在使用图片。上例只有两个视图，因此检查两个字段就够了。多窗口、多图标可参考 Full Demo 的 [SpriteAssetCache 和 SpriteHandler](../Samples~/DynamicAtlasDemo/Test/SpriteHandler.cs)：首次引用才加载，最后一个引用结束才卸载；每个视图记录自己最新请求的键。
- **Handler** 接收图集纹理和像素矩形。宿主拥有用 `Sprite.Create` 创建的 Sprite，重排时先替换所有活跃视图，再销毁旧 Sprite。图集纹理由 Manager 管理。

更多图片只需在同样的目录结构下添加源图并重新生成。切换构建目标后要按目标平台重新生成数据，默认移动纹理格式为 ASTC 4×4。构建设置与传统图集对比步骤见[包 README](../README.md)。
