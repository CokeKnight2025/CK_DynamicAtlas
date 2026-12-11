using System;
using System.Collections.Generic;

namespace CK.DynamicAtlas.Runtime
{
    // =========================================================================
    // [模块]: 核心接口与零 GC 数据结构
    // =========================================================================

    public interface IDynamicAtlasHandler
    {
        void OnDataLoaded(string atlasName, string spriteName, UnityEngine.Texture2D atlasTexture, UnityEngine.Rect pixelRect);
        void OnDataRepacked(string atlasName, string spriteName, UnityEngine.Texture2D newAtlasTexture, UnityEngine.Rect newPixelRect);
        void OnDataReleased(string atlasName, string spriteName);
    }

    /// <summary>
    /// 消除 Lambda 闭包 GC 的回调接口
    /// </summary>
    public interface IPackRequest
    {
        string AtlasName { get; }
        string SpriteName { get; }
        int AllocW { get; }
        int AllocH { get; }
        void OnPackCompleted(bool success, int x, int y, uint id);

        /// <summary>
        /// R-05 修复：OnPackCompleted 之后由 AtlasPacker 回查——
        /// 任务是否在回调中接管了该装箱结果（取消/失败的任务不接管）。
        /// 返回 false 表示无人接管，AtlasPacker 必须当场 Free 该 allocId，否则泄漏。
        /// </summary>
        bool HasAcceptedPackResult(uint allocId);
    }

    /// <summary>
    /// 零 GC 的字典查询键，预计算 HashCode 避免每次 TryGetValue 时遍历字符串
    /// </summary>
    internal readonly struct AtlasKey : IEquatable<AtlasKey>
    {
        public readonly string AtlasName;
        public readonly string SpriteName;
        private readonly int _hashCode;

        public AtlasKey(string atlas, string sprite)
        {
            AtlasName = atlas;
            SpriteName = sprite;
            unchecked
            {
                int hash = 17;
                hash = hash * 31 + (atlas != null ? atlas.GetHashCode() : 0);
                hash = hash * 31 + (sprite != null ? sprite.GetHashCode() : 0);
                _hashCode = hash;
            }
        }

        public bool Equals(AtlasKey other) => AtlasName == other.AtlasName && SpriteName == other.SpriteName;
        public override bool Equals(object obj) => obj is AtlasKey other && Equals(other);
        public override int GetHashCode() => _hashCode;
    }

    // 针对加载队列的高效排序结构 (实现 IComparable 避免 Sort 传入委托产生 GC)
    internal struct LoadSortItem : IComparable<LoadSortItem>
    {
        public AtlasKey Key;
        public AtlasRegionRecord Record;
        public int Width;
        public int Height;
        public int MaxSide;
        public int Area;
        public int Diff;

        public int CompareTo(LoadSortItem other)
        {
            int maxCmp = other.MaxSide.CompareTo(MaxSide);
            if (maxCmp != 0) return maxCmp;

            int areaCmp = other.Area.CompareTo(Area);
            if (areaCmp != 0) return areaCmp;

            return Diff.CompareTo(other.Diff);
        }
    }

    // =========================================================================
    // [模块]: 状态数据库 (剥离 AtlasManager 的字典管理)
    // =========================================================================

    internal enum RegionLoadState { Loading, Loaded, Failed }

    internal class AtlasRegionRecord
    {
        public string AtlasName; public string SpriteName;
        public RegionLoadState State;
        public bool UploadFirst;
        public AtlasLoadProfile.Load Trace;
        public List<Action<bool>> PendingCallbacks = new List<Action<bool>>();

        public int PixelWidth; public int PixelHeight;
        public int AllocW; public int AllocH;
        public int AllocX; public int AllocY;
        public uint AllocId;
        public int TempPixelX; public int TempPixelY;
    }

    internal class AssemblyTask : IPackRequest
    {
        public string AtlasName { get; set; }
        public string SpriteName { get; set; }
        public int AllocW { get; set; }
        public int AllocH { get; set; }

        public bool IsIoReady = false;
        public UnityEngine.Texture2D LoadedContainer;
        public int PixelWidth; public int PixelHeight;

        public bool IsPackReady = false;
        public bool PackSuccess = false;
        public int AllocX; public int AllocY;
        public uint AllocId;

        public bool IsFailed = false;
        public bool IsCancelled = false;
        public bool IsBothReady => IsIoReady && IsPackReady;

        public Action<AssemblyTask> AssemblyCheckCallback;

        // 实现 IPackRequest，直接接收底层装箱结果
        public void OnPackCompleted(bool success, int x, int y, uint id)
        {
            if (IsCancelled || IsFailed) return; // Manager 会统一处理清理

            IsPackReady = true;
            PackSuccess = success;
            if (success)
            {
                AllocX = x; AllocY = y; AllocId = id;
            }
            AssemblyCheckCallback?.Invoke(this);
        }

        // R-05 修复：只有「未取消/未失败且装箱成功」的任务才算接管了该分配；
        // 取消任务走到这里返回 false，AtlasPacker 会当场释放迟到的装箱结果。
        public bool HasAcceptedPackResult(uint allocId)
        {
            return !IsCancelled && !IsFailed && IsPackReady && PackSuccess && AllocId == allocId;
        }
    }

    /// <summary>
    /// 统一管理所有状态，提供无 LINQ、无 GC 的数据检索视图
    /// </summary>
    internal class AtlasStateDatabase
    {
        private Dictionary<AtlasKey, AtlasRegionRecord> _records = new Dictionary<AtlasKey, AtlasRegionRecord>();
        private Dictionary<AtlasKey, AssemblyTask> _tasks = new Dictionary<AtlasKey, AssemblyTask>();
        private Dictionary<string, HashSet<string>> _atlasToSprites = new Dictionary<string, HashSet<string>>();

        public bool TryGetRecord(AtlasKey key, out AtlasRegionRecord record) => _records.TryGetValue(key, out record);
        public void AddRecord(AtlasKey key, AtlasRegionRecord record) => _records[key] = record;
        public void RemoveRecord(AtlasKey key) => _records.Remove(key);

        public bool TryGetTask(AtlasKey key, out AssemblyTask task) => _tasks.TryGetValue(key, out task);
        public void AddTask(AtlasKey key, AssemblyTask task) => _tasks[key] = task;
        public void RemoveTask(AtlasKey key) => _tasks.Remove(key);

        public void LinkSpriteToAtlas(string atlasName, string spriteName)
        {
            if (!_atlasToSprites.TryGetValue(atlasName, out var set))
            {
                set = new HashSet<string>();
                _atlasToSprites[atlasName] = set;
            }
            set.Add(spriteName);
        }

        public void UnlinkSprite(string atlasName, string spriteName)
        {
            if (_atlasToSprites.TryGetValue(atlasName, out var set))
            {
                set.Remove(spriteName);
                if (set.Count == 0) _atlasToSprites.Remove(atlasName);
            }
        }

        public List<string> GetSpriteList(string atlasName) => _atlasToSprites.TryGetValue(atlasName, out var set) ? new List<string>(set) : null;

        /// <summary>
        /// 为 Repack 准备数据集合（完全避免使用 LINQ）
        /// </summary>
        public void FillRepackElements(List<RepackItemInfo> elements, Queue<AssemblyTask> deferredTasks)
        {
            foreach (var record in _records.Values)
            {
                if (record.State == RegionLoadState.Loaded)
                    elements.Add(new RepackItemInfo { UserData = record, AllocW = record.AllocW, AllocH = record.AllocH });
            }

            foreach (var task in _tasks.Values)
            {
                if (task.IsPackReady && !task.IsCancelled)
                    elements.Add(new RepackItemInfo { UserData = task, AllocW = task.AllocW, AllocH = task.AllocH });
            }

            foreach (var task in deferredTasks)
            {
                if (task.IsPackReady && !task.IsCancelled)
                    elements.Add(new RepackItemInfo { UserData = task, AllocW = task.AllocW, AllocH = task.AllocH });
            }
        }

        public void ClearAll()
        {
            // A streamer may still return a decoded buffer after the same key is requested again.
            foreach (var task in _tasks.Values) task.IsCancelled = true;
            _records.Clear();
            _tasks.Clear();
            _atlasToSprites.Clear();
        }
    }
}