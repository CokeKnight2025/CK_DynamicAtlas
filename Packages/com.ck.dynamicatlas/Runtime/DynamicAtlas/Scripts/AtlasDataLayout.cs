namespace CK.DynamicAtlas.Runtime
{
    /// <summary>
    /// 图集数据集固定目录布局约定（Editor 生成端与 Runtime 加载端共享）。
    /// 固定覆盖方案：每个数据集目录直接持有 AtlasManifest.txt 与 &lt;atlas&gt;.txt/.sasdata，
    /// 无版本指针/历史目录。
    /// </summary>
    public static class AtlasDataLayout
    {
        /// <summary>
        /// 未完成标记文件名：覆盖开始即写入数据集目录，全部产物与索引成功提交后才删除。
        /// 加载入口、自检与构建入口检测到该标记即拒绝使用数据并提示重新生成。
        /// 该标记只表示本次输出是否完整，不承载版本 ID、历史或回滚。
        /// </summary>
        public const string IncompleteMarkerFileName = ".incomplete";
    }
}
