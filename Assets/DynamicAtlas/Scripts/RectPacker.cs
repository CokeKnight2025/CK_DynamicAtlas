using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using System.Runtime.CompilerServices;

namespace CK.DynamicAtlas.Runtime
{
    [BurstCompile]
    public struct RectPacker : System.IDisposable
    {
        public const int GRID_SIZE = 1024;
        private const int ULONGS_PER_ROW = GRID_SIZE / 64; // 16

        // =========================================================================
        // 分级水位线配置 (可在文件头/外部自由修改，建议密度集中在常用尺寸)
        // 逻辑：如果分配一个 20x20，最大边长20，会被归入 24 这个 Bucket (Index 2)
        // =========================================================================
        public static readonly int[] DefaultBucketSizes = { 
            8, 16, 24, 32, 48, 64, 96, 128, 256, 512, 1024 
        };

        public NativeArray<ulong> Map;
        public NativeArray<ushort> SkipTable;
        
        // [优化] 分级水位线：记录每个 Bucket 的起始 Y 坐标
        public NativeArray<int> TieredLowestY;
        // [优化] 存储上面配置的阈值，供 Burst 环境下极速读取
        public NativeArray<int> BucketThresholds;
        public int BucketCount;

        public bool IsCreated => Map.IsCreated;

        /// <summary>
        /// 初始化分配器
        /// </summary>
        /// <param name="customBuckets">如果不传，则使用文件头的 DefaultBucketSizes</param>
        public void Initialize(Unity.Collections.Allocator allocator, int[] customBuckets = null)
        {
            int[] buckets = customBuckets ?? DefaultBucketSizes;
            BucketCount = buckets.Length;

            Map = new NativeArray<ulong>(GRID_SIZE * ULONGS_PER_ROW, allocator);
            SkipTable = new NativeArray<ushort>(GRID_SIZE, allocator);
            TieredLowestY = new NativeArray<int>(BucketCount, allocator);
            BucketThresholds = new NativeArray<int>(BucketCount, allocator);

            for (int i = 0; i < BucketCount; i++)
            {
                BucketThresholds[i] = buckets[i];
                TieredLowestY[i] = 0;
            }

            for (int i = 0; i < GRID_SIZE; i++)
            {
                SkipTable[i] = (ushort)GRID_SIZE;
            }
        }

        public void Dispose()
        {
            if (Map.IsCreated) Map.Dispose();
            if (SkipTable.IsCreated) SkipTable.Dispose();
            if (TieredLowestY.IsCreated) TieredLowestY.Dispose();
            if (BucketThresholds.IsCreated) BucketThresholds.Dispose();
        }

        // -------------------------------------------------------------------------
        //  分配与释放
        // -------------------------------------------------------------------------
        
        [BurstCompile]
        public bool Allocate(int width, int height, out int outX, out int outY)
        {
            if (width <= 0 || height <= 0 || width > GRID_SIZE || height > GRID_SIZE)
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
                    return true;
                }
            }
            return false;
        }

        [BurstCompile]
        public void Free(int x, int y, int width, int height)
        {
            unsafe
            {
                ulong* mapPtr = (ulong*)Map.GetUnsafePtr();
                ushort* skipPtr = (ushort*)SkipTable.GetUnsafePtr();
                
                MarkRegionNoSkipUpdate(mapPtr, x, y, width, height, false);

                for (int r = y; r < y + height; r++) 
                {
                    UpdateSkipTable(mapPtr, skipPtr, r);
                }

                // [核心] 释放大块时，连带把所有比它小的 Bucket 水位线全部拉低，避免空间浪费
                int bucketIndex = GetBucketIndex(width, height);
                for (int b = 0; b <= bucketIndex; b++)
                {
                    TieredLowestY[b] = math.min(TieredLowestY[b], y);
                }
            }
        }

        [BurstCompile]
        public void FreeAll()
        {
            Free(0, 0, GRID_SIZE, GRID_SIZE);
            for (int i = 0; i < BucketCount; i++) TieredLowestY[i] = 0;
        }

        // -------------------------------------------------------------------------
        //  底层算法
        // -------------------------------------------------------------------------

        // [优化] O(N) 极速映射尺寸到 Bucket (由于 N 很小，循环比复杂运算更贴合 CPU 缓存)
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private int GetBucketIndex(int width, int height)
        {
            int maxEdge = math.max(width, height);
            for (int i = 0; i < BucketCount; i++)
            {
                if (maxEdge <= BucketThresholds[i]) return i;
            }
            return BucketCount - 1; 
        }

        private unsafe bool InternalAllocateNoSkipUpdate(int width, int height, out int outX, out int outY, ulong* mapPtr, ushort* skipPtr)
        {
            int bucketIndex = GetBucketIndex(width, height);
            int startY = TieredLowestY[bucketIndex]; // 从分级水位线开搜
            bool allRowsFullSoFar = true;

            for (int y = startY; y <= GRID_SIZE - height; y++)
            {
                if (skipPtr[y] < width) continue;

                allRowsFullSoFar = false;
                int searchOffset = 0;

                while (true)
                {
                    int startX = FindContinuousZerosInRowFast(mapPtr, y, width, searchOffset);
                    if (startX == -1) break;

                    int failY = CheckVerticalSpaceEx(mapPtr, skipPtr, startX, y + 1, width, height - 1);
                    if (failY == -1)
                    {
                        MarkRegionNoSkipUpdate(mapPtr, startX, y, width, height, true);
                        outX = startX;
                        outY = y;

                        // [激进策略] 成功分配后，将当前水位线提升至 outY。
                        // 即使上方有缝隙，也被舍弃，换取下次寻找极致的速度。
                        TieredLowestY[bucketIndex] = math.max(TieredLowestY[bucketIndex], outY);
                        return true;
                    }

                    if (skipPtr[failY] < width)
                    {
                        y = failY; // 依然保留 Y轴大跳跃 (Guillotine)
                        break; 
                    }

                    searchOffset = startX + 1;
                    if (searchOffset > GRID_SIZE - width) break;
                }
            }

            // 彻底装不下该级别时，将水位线沉底
            if (allRowsFullSoFar) TieredLowestY[bucketIndex] = GRID_SIZE - height + 1;

            outX = -1; outY = -1;
            return false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private unsafe int FindContinuousZerosInRowFast(ulong* mapPtr, int rowY, int width, int startBitIndex)
        {
            int rowBaseIndex = rowY * ULONGS_PER_ROW;
            int startWord = startBitIndex / 64;
            int startOffset = startBitIndex % 64;
            int currentRun = 0;

            for (int i = startWord; i < ULONGS_PER_ROW; i++)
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
        private unsafe int CheckVerticalSpaceEx(ulong* mapPtr, ushort* skipPtr, int startX, int startY, int width, int height)
        {
            if (height <= 0) return -1;

            int endX = startX + width;
            int startWord = startX / 64;
            int endWord = (endX - 1) / 64;

            ulong* rowMasks = stackalloc ulong[ULONGS_PER_ROW];
            for (int i = 0; i < ULONGS_PER_ROW; i++) rowMasks[i] = 0UL;

            for (int i = startWord; i <= endWord; i++)
            {
                int localStart = (i == startWord) ? (startX % 64) : 0;
                int localEnd = (i == endWord) ? ((endX - 1) % 64) : 63;
                int numBits = localEnd - localStart + 1;
                ulong mask = (numBits == 64) ? ~0UL : ((1UL << numBits) - 1);
                rowMasks[i] = mask << localStart;
            }

            for (int y = startY; y < startY + height; y++)
            {
                if (skipPtr[y] < width) return y; 

                int rowBaseIndex = y * ULONGS_PER_ROW;
                for (int i = startWord; i <= endWord; i++)
                {
                    if ((mapPtr[rowBaseIndex + i] & rowMasks[i]) != 0) return y; 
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

            ulong* rowMasks = stackalloc ulong[ULONGS_PER_ROW];
            for (int i = 0; i < ULONGS_PER_ROW; i++) rowMasks[i] = 0UL;

            for (int i = startWord; i <= endWord; i++)
            {
                int localStart = (i == startWord) ? (x % 64) : 0;
                int localEnd = (i == endWord) ? ((endX - 1) % 64) : 63;
                int numBits = localEnd - localStart + 1;
                ulong mask = (numBits == 64) ? ~0UL : ((1UL << numBits) - 1);
                rowMasks[i] = mask << localStart;
            }

            for (int r = y; r < y + height; r++)
            {
                int rowBaseIndex = r * ULONGS_PER_ROW;
                for (int i = startWord; i <= endWord; i++)
                {
                    if (occupied) mapPtr[rowBaseIndex + i] |= rowMasks[i];
                    else mapPtr[rowBaseIndex + i] &= ~rowMasks[i];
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
            int rowBaseIndex = rowY * ULONGS_PER_ROW;
            int maxRunInRow = 0;
            int currentCrossWordRun = 0;

            for (int i = 0; i < ULONGS_PER_ROW; i++)
            {
                ulong word = mapPtr[rowBaseIndex + i];
                if (word == 0UL) currentCrossWordRun += 64;
                else if (word == ~0UL)
                {
                    maxRunInRow = math.max(maxRunInRow, currentCrossWordRun);
                    currentCrossWordRun = 0;
                }
                else
                {
                    int rightZeros = math.tzcnt(word);
                    currentCrossWordRun += rightZeros;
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
