using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using System.Runtime.CompilerServices;
using System.Linq;

namespace CK.RuntimePacker
{
    [BurstCompile]
    public struct RectPacker : IBinPacker
    {
        public static readonly int[] DefaultBucketSizes = {
            2, 4, 8, 16, 20, 24, 28, 32, 36, 40, 48, 64, 96, 128
        };
        public static readonly int DefaultGridSize = 1024;
        private const int MAX_WORDS = 128;

        public int GridSize;
        public int UlongsPerRow;

        // [新增] 定义什么是“碎片”。当一行的最大连续空间小于此值时，该行剩余空间被视为死区。
        public int FragmentationThreshold;

        public NativeArray<ulong> Map;
        public NativeArray<ushort> SkipTable;
        public NativeArray<int> TieredLowestY;
        public NativeArray<int> BucketThresholds;
        public NativeArray<byte> BucketIndexLookup;

        internal struct AllocMeta
        {
            public ushort x, y, width, height;
            public int nextFree;
            public byte generation;
        }

        private NativeList<AllocMeta> AllocMetaData;
        private NativeArray<int> MetaState; // MetaState[0] 存储 freeListHead

        // [新增] 用于存储已占用面积，使用 NativeArray 避免 Struct 值拷贝导致状态不同步
        private NativeArray<long> AreaState; // AreaState[0] 存储 UsedArea

        public int BucketCount;
        public bool IsCreated => Map.IsCreated;

        public RectPacker(int gridSize, Unity.Collections.Allocator allocator, int[] customBuckets = null)
        {
            GridSize = 0;
            UlongsPerRow = 0;
            BucketCount = 0;
            FragmentationThreshold = 32; // 默认碎片判定阈值

            Map = new NativeArray<ulong>();
            SkipTable = new NativeArray<ushort>();
            TieredLowestY = new NativeArray<int>();
            BucketThresholds = new NativeArray<int>();
            BucketIndexLookup = new NativeArray<byte>();

            AllocMetaData = new NativeList<AllocMeta>();
            MetaState = new NativeArray<int>();
            AreaState = new NativeArray<long>();

            Initialize(gridSize, allocator, customBuckets);
        }

        private void Initialize(int gridSize, Unity.Collections.Allocator allocator, int[] customBuckets = null)
        {
            if (IsCreated) Dispose();

            GridSize = (gridSize + 63) / 64 * 64;
            UlongsPerRow = GridSize / 64;

            if (UlongsPerRow > MAX_WORDS)
                throw new System.ArgumentOutOfRangeException(nameof(gridSize), $"GridSize exceeds max supported size ({MAX_WORDS * 64}).");

            int[] buckets;
            if (customBuckets != null) buckets = customBuckets;
            else if (gridSize > DefaultGridSize) buckets = DefaultBucketSizes.Select(x => x * (gridSize / DefaultGridSize)).ToArray();
            else if (gridSize < DefaultGridSize) buckets = DefaultBucketSizes.Select(x => x / (DefaultGridSize / gridSize)).Where(x => x > 1).ToArray();
            else buckets = DefaultBucketSizes;

            BucketCount = buckets.Length;

            Map = new NativeArray<ulong>(GridSize * UlongsPerRow, allocator);
            SkipTable = new NativeArray<ushort>(GridSize, allocator);
            TieredLowestY = new NativeArray<int>(BucketCount, allocator);
            BucketThresholds = new NativeArray<int>(BucketCount, allocator);
            BucketIndexLookup = new NativeArray<byte>(GridSize + 1, allocator);

            AllocMetaData = new NativeList<AllocMeta>(1024, allocator);

            MetaState = new NativeArray<int>(1, allocator);
            MetaState[0] = -1;

            // [新增] 初始化面积状态
            AreaState = new NativeArray<long>(1, allocator);
            AreaState[0] = 0;

            for (int i = 0; i < BucketCount; i++)
            {
                BucketThresholds[i] = buckets[i];
                TieredLowestY[i] = 0;
            }

            for (int i = 0; i < GridSize; i++)
            {
                SkipTable[i] = (ushort)GridSize;
            }

            for (int size = 0; size <= GridSize; size++)
            {
                byte bIdx = (byte)(BucketCount - 1);
                for (int i = 0; i < BucketCount; i++)
                {
                    if (size <= buckets[i])
                    {
                        bIdx = (byte)i;
                        break;
                    }
                }
                BucketIndexLookup[size] = bIdx;
            }
        }

        public void Dispose()
        {
            if (Map.IsCreated) Map.Dispose();
            if (SkipTable.IsCreated) SkipTable.Dispose();
            if (TieredLowestY.IsCreated) TieredLowestY.Dispose();
            if (BucketThresholds.IsCreated) BucketThresholds.Dispose();
            if (BucketIndexLookup.IsCreated) BucketIndexLookup.Dispose();
            if (AllocMetaData.IsCreated) AllocMetaData.Dispose();
            if (MetaState.IsCreated) MetaState.Dispose();
            if (AreaState.IsCreated) AreaState.Dispose(); // [新增]
        }

        // =========================================================================
        //  [新增] 接口实现：占用量分析
        // =========================================================================

        public float GetActualUsagePercentage()
        {
            if (!IsCreated) return 0f;
            long totalArea = (long)GridSize * GridSize;
            if (totalArea == 0) return 0f;
            return math.clamp((float)((double)AreaState[0] / totalArea), 0f, 1f);
        }

        [BurstCompile(CompileSynchronously = true, DisableSafetyChecks = true)]
        public unsafe float GetEstimatedUsage()
        {
            if (!IsCreated) return 0f;
            long totalArea = (long)GridSize * GridSize;
            if (totalArea == 0) return 0f;

            long actualUsed = AreaState[0];
            long deadSpace = 0;

            ulong* mapPtr = (ulong*)Map.GetUnsafePtr();
            ushort* skipPtr = (ushort*)SkipTable.GetUnsafePtr();

            // 逐行扫描：如果某行的最大连续空白区域小于阈值，说明该行被严重碎片化
            for (int y = 0; y < GridSize; y++)
            {
                if (skipPtr[y] < FragmentationThreshold)
                {
                    int rowBase = y * UlongsPerRow;
                    int bitsSetInRow = 0;

                    // 利用 CPU 的 POPCNT 指令极速统计该行的绝对占用像素
                    for (int i = 0; i < UlongsPerRow; i++)
                    {
                        bitsSetInRow += math.countbits(mapPtr[rowBase + i]);
                    }

                    // 该行剩余的所有 0 比特位，在实际分配中已无法使用，计入死区
                    deadSpace += (GridSize - bitsSetInRow);
                }
            }

            return math.clamp((float)((double)(actualUsed + deadSpace) / totalArea), 0f, 1f);
        }

        // -------------------------------------------------------------------------
        //  分配与释放
        // -------------------------------------------------------------------------

        [BurstCompile]
        public bool Allocate(int width, int height, out int outX, out int outY, out uint allocId)
        {
            allocId = 0;
            if (width <= 0 || height <= 0 || width > GridSize || height > GridSize)
            {
                outX = -1; outY = -1;
                return false;
            }

            unsafe
            {
                ulong* mapPtr = (ulong*)Map.GetUnsafePtr();
                ushort* skipPtr = (ushort*)SkipTable.GetUnsafePtr();

                if (InternalAllocateNoSkipUpdate(width, height, out outX, out outY, mapPtr, skipPtr))
                {
                    for (int r = outY; r < outY + height; r++)
                    {
                        UpdateSkipTable(mapPtr, skipPtr, r);
                    }

                    allocId = RecordAllocation(outX, outY, width, height);

                    // [新增] 增量记录绝对占用面积
                    AreaState[0] += (long)width * height;

                    return true;
                }
            }
            return false;
        }

        [BurstCompile]
        public int AllocateBatch(NativeArray<int2> sizes, NativeArray<int2> outPositions, NativeArray<uint> outAllocIds)
        {
            int allocatedCount = 0;
            for (int i = 0; i < sizes.Length; i++)
            {
                if (Allocate(sizes[i].x, sizes[i].y, out int x, out int y, out uint id))
                {
                    outPositions[i] = new int2(x, y);
                    outAllocIds[i] = id;
                    allocatedCount++;
                }
                else
                {
                    outPositions[i] = new int2(-1, -1);
                    outAllocIds[i] = 0;
                }
            }
            return allocatedCount;
        }

        [BurstCompile]
        public void Free(uint allocId)
        {
            int index = (int)(allocId & 0x00FFFFFF);
            uint gen = allocId >> 24;

            if (index < 0 || index >= AllocMetaData.Length) return;

            var meta = AllocMetaData[index];
            if (meta.nextFree != -1 || meta.generation != gen) return;

            int x = meta.x;
            int y = meta.y;
            int width = meta.width;
            int height = meta.height;

            unsafe
            {
                ulong* mapPtr = (ulong*)Map.GetUnsafePtr();
                ushort* skipPtr = (ushort*)SkipTable.GetUnsafePtr();

                MarkRegionNoSkipUpdate(mapPtr, x, y, width, height, false);

                for (int r = y; r < y + height; r++)
                {
                    UpdateSkipTable(mapPtr, skipPtr, r);
                }

                int bucketIndex = GetBucketIndex(width, height);
                for (int b = 0; b <= bucketIndex; b++)
                {
                    TieredLowestY[b] = math.min(TieredLowestY[b], y);
                }
            }

            // 归还至对象池
            meta.nextFree = MetaState[0];
            MetaState[0] = index;
            AllocMetaData[index] = meta;

            // [新增] 释放绝对占用面积
            AreaState[0] -= (long)width * height;
        }

        [BurstCompile]
        public void FreeAll()
        {
            unsafe
            {
                ulong* mapPtr = (ulong*)Map.GetUnsafePtr();
                UnsafeUtility.MemClear(mapPtr, Map.Length * sizeof(ulong));

                ushort* skipPtr = (ushort*)SkipTable.GetUnsafePtr();
                for (int i = 0; i < GridSize; i++)
                {
                    skipPtr[i] = (ushort)GridSize;
                }
            }

            for (int i = 0; i < BucketCount; i++) TieredLowestY[i] = 0;

            AllocMetaData.Clear();
            MetaState[0] = -1;
            AreaState[0] = 0; // [新增]
        }

        // -------------------------------------------------------------------------
        //  底层算法与数据管理
        // -------------------------------------------------------------------------

        private uint RecordAllocation(int x, int y, int width, int height)
        {
            int index = MetaState[0];
            if (index != -1)
            {
                var meta = AllocMetaData[index];
                MetaState[0] = meta.nextFree;

                meta.x = (ushort)x;
                meta.y = (ushort)y;
                meta.width = (ushort)width;
                meta.height = (ushort)height;
                meta.nextFree = -1;
                meta.generation++;

                AllocMetaData[index] = meta;
                return ((uint)meta.generation << 24) | (uint)index;
            }
            else
            {
                index = AllocMetaData.Length;
                AllocMetaData.Add(new AllocMeta
                {
                    x = (ushort)x,
                    y = (ushort)y,
                    width = (ushort)width,
                    height = (ushort)height,
                    nextFree = -1,
                    generation = 0
                });
                return (uint)index;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private int GetBucketIndex(int width, int height)
        {
            return BucketIndexLookup[math.max(width, height)];
        }

        private unsafe bool InternalAllocateNoSkipUpdate(int width, int height, out int outX, out int outY, ulong* mapPtr, ushort* skipPtr)
        {
            int bucketIndex = GetBucketIndex(width, height);
            int startY = TieredLowestY[bucketIndex];
            bool allRowsFullSoFar = true;

            for (int y = startY; y <= GridSize - height; y++)
            {
                if (skipPtr[y] < width) continue;

                allRowsFullSoFar = false;
                int searchOffset = 0;

                while (true)
                {
                    int startX = FindContinuousZerosInRowFast(mapPtr, y, width, searchOffset);
                    if (startX == -1) break;

                    int failY = CheckVerticalSpaceEx(mapPtr, skipPtr, startX, y + 1, width, height - 1, out int failX);
                    if (failY == -1)
                    {
                        MarkRegionNoSkipUpdate(mapPtr, startX, y, width, height, true);
                        outX = startX;
                        outY = y;

                        TieredLowestY[bucketIndex] = math.max(TieredLowestY[bucketIndex], outY);
                        return true;
                    }

                    if (skipPtr[failY] < width)
                    {
                        y = failY;
                        break;
                    }

                    searchOffset = math.max(startX + 1, failX + 1);
                    if (searchOffset > GridSize - width) break;
                }
            }

            if (allRowsFullSoFar) TieredLowestY[bucketIndex] = GridSize - height + 1;

            outX = -1; outY = -1;
            return false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private unsafe int FindContinuousZerosInRowFast(ulong* mapPtr, int rowY, int width, int startBitIndex)
        {
            int rowBaseIndex = rowY * UlongsPerRow;
            int startWord = startBitIndex / 64;
            int startOffset = startBitIndex % 64;
            int currentRun = 0;

            for (int i = startWord; i < UlongsPerRow; i++)
            {
                ulong word = mapPtr[rowBaseIndex + i];

                if (i == startWord && startOffset > 0)
                {
                    word |= (1UL << startOffset) - 1;
                }

                if (word == ~0UL)
                {
                    currentRun = 0;
                    continue;
                }

                if (word == 0UL)
                {
                    currentRun += 64;
                    if (currentRun >= width) return ((i + 1) * 64) - currentRun;
                    continue;
                }

                int bitPos = 0;
                ulong tempWord = word;

                while (bitPos < 64)
                {
                    if (tempWord == ~0UL)
                    {
                        currentRun = 0;
                        break;
                    }
                    if (tempWord == 0UL)
                    {
                        currentRun += (64 - bitPos);
                        if (currentRun >= width) return (i * 64) + 64 - currentRun;
                        break;
                    }

                    int tz = math.tzcnt(tempWord);
                    if (tz > 0)
                    {
                        currentRun += tz;
                        if (currentRun >= width) return (i * 64) + bitPos + tz - width;
                        bitPos += tz;
                        tempWord >>= tz;
                    }
                    else
                    {
                        int ones = math.tzcnt(~tempWord);
                        currentRun = 0;
                        bitPos += ones;
                        if (bitPos >= 64) break;
                        tempWord >>= ones;
                    }
                }
            }
            return -1;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private unsafe int CheckVerticalSpaceEx(ulong* mapPtr, ushort* skipPtr, int startX, int startY, int width, int height, out int failX)
        {
            failX = -1;
            if (height <= 0) return -1;

            int endX = startX + width;
            int startWord = startX / 64;
            int endWord = (endX - 1) / 64;
            int wordCount = endWord - startWord + 1;

            ulong* rowMasks = stackalloc ulong[MAX_WORDS];

            for (int i = 0; i < wordCount; i++)
            {
                int currentWord = startWord + i;
                int localStart = (currentWord == startWord) ? (startX % 64) : 0;
                int localEnd = (currentWord == endWord) ? ((endX - 1) % 64) : 63;
                int numBits = localEnd - localStart + 1;
                ulong mask = (numBits == 64) ? ~0UL : ((1UL << numBits) - 1);
                rowMasks[i] = mask << localStart;
            }

            for (int y = startY; y < startY + height; y++)
            {
                if (skipPtr[y] < width)
                {
                    failX = startX;
                    return y;
                }

                int rowBaseIndex = y * UlongsPerRow;
                for (int i = 0; i < wordCount; i++)
                {
                    ulong collisionMask = mapPtr[rowBaseIndex + startWord + i] & rowMasks[i];
                    if (collisionMask != 0)
                    {
                        int maxBit = 63 - math.lzcnt(collisionMask);
                        failX = (startWord + i) * 64 + maxBit;
                        return y;
                    }
                }
            }
            return -1;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private unsafe void MarkRegionNoSkipUpdate(ulong* mapPtr, int x, int y, int width, int height, bool occupied)
        {
            int endX = x + width;
            int startWord = x / 64;
            int endWord = (endX - 1) / 64;
            int wordCount = endWord - startWord + 1;

            ulong* rowMasks = stackalloc ulong[MAX_WORDS];

            for (int i = 0; i < wordCount; i++)
            {
                int currentWord = startWord + i;
                int localStart = (currentWord == startWord) ? (x % 64) : 0;
                int localEnd = (currentWord == endWord) ? ((endX - 1) % 64) : 63;
                int numBits = localEnd - localStart + 1;
                ulong mask = (numBits == 64) ? ~0UL : ((1UL << numBits) - 1);
                rowMasks[i] = mask << localStart;
            }

            for (int r = y; r < y + height; r++)
            {
                int rowBaseIndex = r * UlongsPerRow;
                for (int i = 0; i < wordCount; i++)
                {
                    if (occupied) mapPtr[rowBaseIndex + startWord + i] |= rowMasks[i];
                    else mapPtr[rowBaseIndex + startWord + i] &= ~rowMasks[i];
                }
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private int GetMaxContinuousZeros(ulong word)
        {
            if (word == 0UL) return 64;
            if (word == ~0UL) return 0;
            ulong inverted = ~word;
            int maxRun = 0;
            while (inverted != 0)
            {
                inverted = inverted & (inverted << 1);
                maxRun++;
            }
            return maxRun;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private unsafe void UpdateSkipTable(ulong* mapPtr, ushort* skipPtr, int rowY)
        {
            int rowBaseIndex = rowY * UlongsPerRow;
            int maxRunInRow = 0;
            int currentCrossWordRun = 0;

            for (int i = 0; i < UlongsPerRow; i++)
            {
                ulong word = mapPtr[rowBaseIndex + i];
                if (word == 0UL)
                {
                    currentCrossWordRun += 64;
                }
                else if (word == ~0UL)
                {
                    maxRunInRow = math.max(maxRunInRow, currentCrossWordRun);
                    currentCrossWordRun = 0;
                }
                else
                {
                    int leftZeros = math.tzcnt(word);
                    currentCrossWordRun += leftZeros;
                    maxRunInRow = math.max(maxRunInRow, currentCrossWordRun);

                    int maxInternalRun = GetMaxContinuousZeros(word);
                    maxRunInRow = math.max(maxRunInRow, maxInternalRun);

                    currentCrossWordRun = math.lzcnt(word);
                }
            }
            maxRunInRow = math.max(maxRunInRow, currentCrossWordRun);
            skipPtr[rowY] = (ushort)maxRunInRow;
        }
    }
}