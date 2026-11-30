# Integrate your first icon

In an empty Unity 2022.3 project, use the core package and one PNG to give two views the same coin icon. Close the inventory while the shop remains visible, repack, and then release the region by closing the shop.

## Generate ui/icon_coin

1. Set the build target to Windows Standalone. Put a recognizable **64 × 64 PNG** at `Assets/Atlas/ui/icon_coin.png`. The folder supplies the atlas name (`ui`), and the filename supplies the Sprite name (`icon_coin`).
2. In the Inspector, set Texture Type to **Default**, disable **Generate Mip Maps**, enable **Override** on the Standalone tab and choose **RGBA Compressed DXT5**. Click **Apply**. Read/Write can remain disabled.
3. In Edit mode select **Tools → CK → DynamicAtlas → Compress Atlas Data (Fast GPU)**. Confirm that `Assets/StreamingAssets/Atlas/AtlasManifest.txt` contains `ui`, that `ui.txt` has a record beginning with `icon_coin,64,64`, and that `ui.sasdata` contains data. Manual generation is sufficient for this Editor exercise.

## Display the region in two views

Create an empty scene with an orthographic camera. Add `CoinViews.cs` below to an empty GameObject. Give it two children with SpriteRenderer components, place them in front of the camera at x = −1 and +1, and assign them to **Backpack** and **Shop**. Enter Play mode. You should see two coins.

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
            if (!ok) Debug.LogError("Could not load ui/icon_coin. Check the generated manifest and platform format.");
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

In the component's context menu choose **Close Backpack → Repack → Close Shop**. The inventory clears, the shop continues displaying the coin from its new region after repacking, and closing the shop releases the region. The two views and their dedicated manager share the lifetime of their parent object.

## Ownership in a host project

- **AtlasManager** owns the physical region keyed by `(atlasName, spriteName)`. Repeated requests for that key reuse the region. A cache hit can call the completion callback synchronously. `UnloadRegion` releases the region or cancels an outstanding load.
- **The view owner** knows who is still using each image. The example checks two fields. For many windows and icons, load on first reference, unload on last release, and remember the latest requested key for each view. [SpriteAssetCache and SpriteHandler](../Samples~/DynamicAtlasDemo/Test/SpriteHandler.cs)
- **The handler** receives a texture and a pixel rectangle. The host owns each Sprite it creates. On repack, replace the Sprite in all active views before destroying the old Sprite. The manager owns the atlas texture.

To add images, keep the same folder structure and regenerate. Rebuild the data for the target platform after switching targets. The default mobile format is ASTC 4×4. [Player builds and conventional atlas comparison](../README_EN.md)
