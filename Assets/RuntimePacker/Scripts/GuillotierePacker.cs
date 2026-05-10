using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;

namespace CK.RuntimePacker
{
    [BurstCompile(CompileSynchronously = true, DisableSafetyChecks = true, OptimizeFor = OptimizeFor.Performance)]
    public struct GuillotierePacker : IBinPacker
    {
        private AtlasAllocator _allocator;
        public bool IsCreated => _allocator.IsCreated;

        public GuillotierePacker(int width, int height, Allocator allocator, AllocatorOptions? options = null)
        {
            _allocator = new AtlasAllocator(new int2(width, height), allocator, options);
        }

        public void Dispose()
        {
            if (_allocator.IsCreated) _allocator.Dispose();
        }

        [BurstCompile(CompileSynchronously = true, DisableSafetyChecks = true, OptimizeFor = OptimizeFor.Performance)]
        public bool Allocate(int width, int height, out int x, out int y, out uint allocId)
        {
            if (_allocator.TryAllocate(new int2(width, height), out Allocation alloc))
            {
                x = alloc.rectangle.min.x;
                y = alloc.rectangle.min.y;
                allocId = alloc.id.value;
                return true;
            }
            x = -1; y = -1; allocId = 0;
            return false;
        }

        // [新增] 批量分配实现
        [BurstCompile(CompileSynchronously = true, DisableSafetyChecks = true, OptimizeFor = OptimizeFor.Performance)]
        public int AllocateBatch(NativeArray<int2> sizes, NativeArray<int2> outPositions, NativeArray<uint> outAllocIds)
        {
            int allocatedCount = 0;
            for (int i = 0; i < sizes.Length; i++)
            {
                if (_allocator.TryAllocate(sizes[i], out Allocation alloc))
                {
                    outPositions[i] = alloc.rectangle.min;
                    outAllocIds[i] = alloc.id.value;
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

        // [改造] 直接接收 allocId 即可
        [BurstCompile(CompileSynchronously = true, DisableSafetyChecks = true, OptimizeFor = OptimizeFor.Performance)]
        public void Free(uint allocId)
        {
            _allocator.Deallocate(new AllocId(allocId));
        }

        [BurstCompile(CompileSynchronously = true, DisableSafetyChecks = true, OptimizeFor = OptimizeFor.Performance)]
        public void FreeAll()
        {
            _allocator.Clear();
        }

        public struct AllocatorOptions
        {
            public int2 alignment;
            public int small_size_threshold;
            public int large_size_threshold;
            public static AllocatorOptions Default => new AllocatorOptions { alignment = new int2(1, 1), small_size_threshold = 32, large_size_threshold = 256 };
        }

        internal struct Rectangle
        {
            public int2 min;
            public int2 max;
            public Rectangle(int2 min, int2 max) { this.min = min; this.max = max; }
            public int2 Size => max - min;
            public int Width => max.x - min.x;
            public int Height => max.y - min.y;
            public bool IsEmpty => Width <= 0 || Height <= 0;
            public static Rectangle Zero() => new Rectangle(int2.zero, int2.zero);
        }

        internal struct AllocIndex
        {
            public uint value;
            public const uint NONE_VALUE = uint.MaxValue;
            public AllocIndex(uint val) => value = val;
            public static AllocIndex NONE => new AllocIndex(NONE_VALUE);
            public bool IsNone => value == NONE_VALUE;
            public bool IsSome => value != NONE_VALUE;
            public int Index => (int)value;
        }

        internal struct AllocId
        {
            public uint value;
            public AllocId(uint val) => value = val;
        }

        internal enum Orientation : byte { Vertical, Horizontal }

        internal static class OrientationExtensions
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public static Orientation Flipped(Orientation o) => o == Orientation.Vertical ? Orientation.Horizontal : Orientation.Vertical;
        }

        internal enum NodeKind : byte { Container, Alloc, Free, Unused }

        [StructLayout(LayoutKind.Sequential, Size = 32)]
        internal struct Node
        {
            public AllocIndex parent;       // 4
            public AllocIndex next_sibling; // 4
            public AllocIndex prev_sibling; // 4
            public Rectangle rect;          // 16
            public byte flags;              // 1
            public byte generation;         // 1  (世代号融合，抹杀双数组 Cache Miss)

            private ushort _pad0;           // 补齐 2 字节至 32 字节完美 Cache Line 对齐

            public NodeKind Kind
            {
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                get => (NodeKind)(flags & 0x03);
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                set => flags = (byte)((flags & ~0x03) | (byte)value);
            }

            public Orientation NodeOrientation
            {
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                get => (Orientation)((flags >> 2) & 0x01);
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                set => flags = (byte)((flags & ~0x04) | ((byte)value << 2));
            }
        }

        internal struct Allocation
        {
            public AllocId id;
            public Rectangle rectangle;
        }

        internal struct GuillotineResult
        {
            public Rectangle splitRect;
            public Rectangle leftoverRect;
            public Orientation orientation;
        }

        // 极限优化：强行填充至 16 字节 (128-bit)，解锁 Burst 编译器完美 SIMD 向量化
        [StructLayout(LayoutKind.Sequential, Size = 16)]
        internal struct FreeCandidate
        {
            public AllocIndex id;
            public int2 size;
            private int _pad0;
        }

        [BurstCompile(CompileSynchronously = true, DisableSafetyChecks = true, OptimizeFor = OptimizeFor.Performance)]
        internal struct AtlasAllocator : IDisposable
        {
            private const int NUM_BUCKETS = 3;
            private const uint IDX_MASK = 0x00FFFFFF;

            private NativeList<Node> nodes;
            private NativeList<FreeCandidate> free_list_0;
            private NativeList<FreeCandidate> free_list_1;
            private NativeList<FreeCandidate> free_list_2;
            private AllocIndex unused_nodes;

            private int2 alignment;
            private int small_size_threshold;
            private int large_size_threshold;
            private int2 size;
            private AllocIndex root_node;

            public bool IsCreated => nodes.IsCreated;

            public AtlasAllocator(int2 size, Allocator allocator, AllocatorOptions? options = null)
            {
                AllocatorOptions opt = options ?? AllocatorOptions.Default;
                alignment = opt.alignment;
                small_size_threshold = opt.small_size_threshold;
                large_size_threshold = opt.large_size_threshold;
                this.size = size;

                int initialCapacity = 16384;
                nodes = new NativeList<Node>(initialCapacity, allocator);
                free_list_0 = new NativeList<FreeCandidate>(1024, allocator);
                free_list_1 = new NativeList<FreeCandidate>(1024, allocator);
                free_list_2 = new NativeList<FreeCandidate>(1024, allocator);

                unused_nodes = AllocIndex.NONE;
                root_node = new AllocIndex(0);

                Clear();
            }

            public void Dispose()
            {
                if (nodes.IsCreated) nodes.Dispose();
                if (free_list_0.IsCreated) free_list_0.Dispose();
                if (free_list_1.IsCreated) free_list_1.Dispose();
                if (free_list_2.IsCreated) free_list_2.Dispose();
            }

            public unsafe void Clear()
            {
                byte nextGen = 0;
                if (nodes.IsCreated && nodes.Length > 0)
                {
                    Node* ptr = (Node*)nodes.GetUnsafePtr();
                    nextGen = unchecked((byte)(ptr[0].generation + 1));
                }

                nodes.Clear();
                nodes.ResizeUninitialized(1);

                Node* rootPtr = (Node*)nodes.GetUnsafePtr();
                rootPtr[0].parent = AllocIndex.NONE;
                rootPtr[0].next_sibling = AllocIndex.NONE;
                rootPtr[0].prev_sibling = AllocIndex.NONE;
                rootPtr[0].rect = new Rectangle(int2.zero, size);
                rootPtr[0].flags = 0;
                rootPtr[0].Kind = NodeKind.Free;
                rootPtr[0].NodeOrientation = Orientation.Vertical;
                rootPtr[0].generation = nextGen; // 继承世代，防止 AllocId 碰撞

                root_node = new AllocIndex(0);
                unused_nodes = AllocIndex.NONE;

                free_list_0.Clear();
                free_list_1.Clear();
                free_list_2.Clear();

                int bucket = FreeListForSize(small_size_threshold, large_size_threshold, size);
                var rootCandidate = new FreeCandidate { id = new AllocIndex(0), size = size };

                if (bucket == 0) free_list_0.Add(rootCandidate);
                else if (bucket == 1) free_list_1.Add(rootCandidate);
                else free_list_2.Add(rootCandidate);
            }

            [BurstCompile(CompileSynchronously = true, DisableSafetyChecks = true, OptimizeFor = OptimizeFor.Performance)]
            public unsafe bool TryAllocate(int2 requestedSize, out Allocation allocation)
            {
                allocation = default;
                if (requestedSize.x <= 0 || requestedSize.y <= 0) return false;

                AdjustSize(alignment.x, ref requestedSize.x);
                AdjustSize(alignment.y, ref requestedSize.y);

                AllocIndex chosen_id = FindSuitableRect(requestedSize);
                if (chosen_id.IsNone) return false;

                Node* nodesPtr = (Node*)nodes.GetUnsafePtr();

                Rectangle chosen_rect = nodesPtr[chosen_id.Index].rect;
                Orientation current_orientation = nodesPtr[chosen_id.Index].NodeOrientation;
                AllocIndex chosen_next_sibling = nodesPtr[chosen_id.Index].next_sibling;
                AllocIndex chosen_parent = nodesPtr[chosen_id.Index].parent;

                Rectangle allocated_rect = new Rectangle(chosen_rect.min, chosen_rect.min + requestedSize);

                GuillotineResult gResult = GuillotineRect(chosen_rect, requestedSize, current_orientation);
                Rectangle split_rect = gResult.splitRect;
                Rectangle leftover_rect = gResult.leftoverRect;
                Orientation orientation = gResult.orientation;

                AllocIndex allocated_id;
                AllocIndex split_id;
                AllocIndex leftover_id;

                if (orientation == current_orientation)
                {
                    if (!split_rect.IsEmpty)
                    {
                        split_id = NewNode();
                        nodesPtr = (Node*)nodes.GetUnsafePtr();

                        nodesPtr[split_id.Index].parent = chosen_parent;
                        nodesPtr[split_id.Index].next_sibling = chosen_next_sibling;
                        nodesPtr[split_id.Index].prev_sibling = chosen_id;
                        nodesPtr[split_id.Index].rect = split_rect;
                        nodesPtr[split_id.Index].flags = 0;
                        nodesPtr[split_id.Index].Kind = NodeKind.Free;
                        nodesPtr[split_id.Index].NodeOrientation = current_orientation;

                        nodesPtr[chosen_id.Index].next_sibling = split_id;
                        if (chosen_next_sibling.IsSome) nodesPtr[chosen_next_sibling.Index].prev_sibling = split_id;
                    }
                    else split_id = AllocIndex.NONE;

                    if (!leftover_rect.IsEmpty)
                    {
                        nodesPtr[chosen_id.Index].Kind = NodeKind.Container;
                        allocated_id = NewNode();
                        leftover_id = NewNode();
                        nodesPtr = (Node*)nodes.GetUnsafePtr();

                        nodesPtr[allocated_id.Index].parent = chosen_id;
                        nodesPtr[allocated_id.Index].next_sibling = leftover_id;
                        nodesPtr[allocated_id.Index].prev_sibling = AllocIndex.NONE;
                        nodesPtr[allocated_id.Index].rect = allocated_rect;
                        nodesPtr[allocated_id.Index].flags = 0;
                        nodesPtr[allocated_id.Index].Kind = NodeKind.Alloc;
                        nodesPtr[allocated_id.Index].NodeOrientation = OrientationExtensions.Flipped(current_orientation);

                        nodesPtr[leftover_id.Index].parent = chosen_id;
                        nodesPtr[leftover_id.Index].next_sibling = AllocIndex.NONE;
                        nodesPtr[leftover_id.Index].prev_sibling = allocated_id;
                        nodesPtr[leftover_id.Index].rect = leftover_rect;
                        nodesPtr[leftover_id.Index].flags = 0;
                        nodesPtr[leftover_id.Index].Kind = NodeKind.Free;
                        nodesPtr[leftover_id.Index].NodeOrientation = OrientationExtensions.Flipped(current_orientation);
                    }
                    else
                    {
                        allocated_id = chosen_id;
                        nodesPtr[chosen_id.Index].Kind = NodeKind.Alloc;
                        nodesPtr[chosen_id.Index].rect = allocated_rect;
                        leftover_id = AllocIndex.NONE;
                    }
                }
                else
                {
                    nodesPtr[chosen_id.Index].Kind = NodeKind.Container;
                    if (!split_rect.IsEmpty)
                    {
                        split_id = NewNode();
                        nodesPtr = (Node*)nodes.GetUnsafePtr();

                        nodesPtr[split_id.Index].parent = chosen_id;
                        nodesPtr[split_id.Index].next_sibling = AllocIndex.NONE;
                        nodesPtr[split_id.Index].prev_sibling = AllocIndex.NONE;
                        nodesPtr[split_id.Index].rect = split_rect;
                        nodesPtr[split_id.Index].flags = 0;
                        nodesPtr[split_id.Index].Kind = NodeKind.Free;
                        nodesPtr[split_id.Index].NodeOrientation = OrientationExtensions.Flipped(current_orientation);
                    }
                    else split_id = AllocIndex.NONE;

                    if (!leftover_rect.IsEmpty)
                    {
                        AllocIndex container_id = NewNode();
                        nodesPtr = (Node*)nodes.GetUnsafePtr();

                        nodesPtr[container_id.Index].parent = chosen_id;
                        nodesPtr[container_id.Index].next_sibling = split_id;
                        nodesPtr[container_id.Index].prev_sibling = AllocIndex.NONE;
                        nodesPtr[container_id.Index].rect = Rectangle.Zero();
                        nodesPtr[container_id.Index].flags = 0;
                        nodesPtr[container_id.Index].Kind = NodeKind.Container;
                        nodesPtr[container_id.Index].NodeOrientation = OrientationExtensions.Flipped(current_orientation);

                        if (split_id.IsSome) nodesPtr[split_id.Index].prev_sibling = container_id;

                        allocated_id = NewNode();
                        leftover_id = NewNode();
                        nodesPtr = (Node*)nodes.GetUnsafePtr();

                        nodesPtr[allocated_id.Index].parent = container_id;
                        nodesPtr[allocated_id.Index].next_sibling = leftover_id;
                        nodesPtr[allocated_id.Index].prev_sibling = AllocIndex.NONE;
                        nodesPtr[allocated_id.Index].rect = allocated_rect;
                        nodesPtr[allocated_id.Index].flags = 0;
                        nodesPtr[allocated_id.Index].Kind = NodeKind.Alloc;
                        nodesPtr[allocated_id.Index].NodeOrientation = current_orientation;

                        nodesPtr[leftover_id.Index].parent = container_id;
                        nodesPtr[leftover_id.Index].next_sibling = AllocIndex.NONE;
                        nodesPtr[leftover_id.Index].prev_sibling = allocated_id;
                        nodesPtr[leftover_id.Index].rect = leftover_rect;
                        nodesPtr[leftover_id.Index].flags = 0;
                        nodesPtr[leftover_id.Index].Kind = NodeKind.Free;
                        nodesPtr[leftover_id.Index].NodeOrientation = current_orientation;
                    }
                    else
                    {
                        allocated_id = NewNode();
                        nodesPtr = (Node*)nodes.GetUnsafePtr();

                        nodesPtr[allocated_id.Index].parent = chosen_id;
                        nodesPtr[allocated_id.Index].next_sibling = split_id;
                        nodesPtr[allocated_id.Index].prev_sibling = AllocIndex.NONE;
                        nodesPtr[allocated_id.Index].rect = allocated_rect;
                        nodesPtr[allocated_id.Index].flags = 0;
                        nodesPtr[allocated_id.Index].Kind = NodeKind.Alloc;
                        nodesPtr[allocated_id.Index].NodeOrientation = OrientationExtensions.Flipped(current_orientation);

                        if (split_id.IsSome) nodesPtr[split_id.Index].prev_sibling = allocated_id;
                        leftover_id = AllocIndex.NONE;
                    }
                }

                if (split_id.IsSome) AddFreeRect(split_id, split_rect.Size);
                if (leftover_id.IsSome) AddFreeRect(leftover_id, leftover_rect.Size);

                allocation = new Allocation { id = GetAllocId(allocated_id), rectangle = allocated_rect };
                return true;
            }

            [BurstCompile(CompileSynchronously = true, DisableSafetyChecks = true, OptimizeFor = OptimizeFor.Performance)]
            public unsafe void Deallocate(AllocId nodeId)
            {
                AllocIndex idx = GetIndex(nodeId);
                Node* nodesPtr = (Node*)nodes.GetUnsafePtr();

                // 【新增修复 1】：世代校验 (Generation Check)
                // 从传入的 AllocId 中提取当时分配的世代号 (前 8 bits)
                uint expectedGen = nodeId.value >> 24;

                // 如果当前节点的世代号与外部传入的不匹配，说明该节点早已被回收并分配给了别人，直接忽略过期请求
                if (nodesPtr[idx.Index].generation != expectedGen)
                {
                    return;
                }

                // 【新增修复 2】：防止重复释放 (Double Free)
                // 如果它已经是 Free 状态，直接跳过，防止引发错误的合并链锁反应
                if (nodesPtr[idx.Index].Kind == NodeKind.Free)
                {
                    return;
                }

                nodesPtr[idx.Index].Kind = NodeKind.Free;

                while (true)
                {
                    Orientation orientation = nodesPtr[idx.Index].NodeOrientation;
                    AllocIndex next = nodesPtr[idx.Index].next_sibling;
                    AllocIndex prev = nodesPtr[idx.Index].prev_sibling;

                    if (next.IsSome && nodesPtr[next.Index].Kind == NodeKind.Free)
                    {
                        MergeSiblings(idx, next, orientation, nodesPtr);
                    }

                    if (prev.IsSome && nodesPtr[prev.Index].Kind == NodeKind.Free)
                    {
                        MergeSiblings(prev, idx, orientation, nodesPtr);
                        idx = prev;
                    }

                    AllocIndex parent = nodesPtr[idx.Index].parent;
                    if (nodesPtr[idx.Index].prev_sibling.IsNone && nodesPtr[idx.Index].next_sibling.IsNone && parent.IsSome)
                    {
                        nodesPtr[parent.Index].rect = nodesPtr[idx.Index].rect;
                        nodesPtr[parent.Index].Kind = NodeKind.Free;

                        MarkNodeUnused(idx, nodesPtr);
                        idx = parent;
                    }
                    else
                    {
                        int2 s = nodesPtr[idx.Index].rect.Size;
                        AddFreeRect(idx, s);
                        break;
                    }
                }
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            [Unity.Burst.CompilerServices.SkipLocalsInit]
            private unsafe void CheckBucket(
                [NoAlias] ref NativeList<FreeCandidate> freeList,
                int2 requestedSize,
                bool use_worst_fit,
                ref int candidate_score,
                ref AllocIndex candidate,
                ref int candidate_idx)
            {
                int len = freeList.Length;
                if (len == 0) return;

                FreeCandidate* freeListPtr = (FreeCandidate*)freeList.GetUnsafePtr();
                Node* nodesPtr = (Node*)nodes.GetUnsafePtr();

                int reqX = requestedSize.x;
                int reqY = requestedSize.y;

                int i = 0;
                while (i < len)
                {
                    FreeCandidate fc = freeListPtr[i];

                    // 【修复核心】：获取节点当前的实际尺寸
                    int2 current_size = nodesPtr[fc.id.Index].rect.Size;

                    // 【修复核心】：除了判断 NodeKind.Free，还必须判断尺寸是否发生了任何变动！
                    // 如果尺寸不一致，说明这是一个过期节点（被合并过，或被 Unused 回收池重用生成了新的 Free 块）
                    if (nodesPtr[fc.id.Index].Kind != NodeKind.Free ||
                        current_size.x != fc.size.x ||
                        current_size.y != fc.size.y)
                    {
                        freeListPtr[i] = freeListPtr[len - 1];
                        len--;
                        continue;
                    }

                    int dx = fc.size.x - reqX;
                    int dy = fc.size.y - reqY;

                    if (dx >= 0 && dy >= 0)
                    {
                        if (dx == 0 || dy == 0)
                        {
                            candidate = fc.id;
                            candidate_idx = i;
                            freeList.Length = len;
                            return;
                        }

                        int score = math.min(dx, dy);
                        bool isBetter = use_worst_fit ? (score > candidate_score) : (score < candidate_score);
                        if (isBetter)
                        {
                            candidate_score = score;
                            candidate = fc.id;
                            candidate_idx = i;
                        }
                    }
                    i++;
                }

                freeList.Length = len;
            }

            private AllocIndex FindSuitableRect(int2 requestedSize)
            {
                int ideal_bucket = FreeListForSize(small_size_threshold, large_size_threshold, requestedSize);
                bool use_worst_fit = ideal_bucket == 2;

                for (int bucket = ideal_bucket; bucket < NUM_BUCKETS; bucket++)
                {
                    int candidate_score = use_worst_fit ? 0 : int.MaxValue;
                    AllocIndex candidate = AllocIndex.NONE;
                    int candidate_idx = -1;

                    if (bucket == 0) CheckBucket(ref free_list_0, requestedSize, use_worst_fit, ref candidate_score, ref candidate, ref candidate_idx);
                    else if (bucket == 1) CheckBucket(ref free_list_1, requestedSize, use_worst_fit, ref candidate_score, ref candidate, ref candidate_idx);
                    else CheckBucket(ref free_list_2, requestedSize, use_worst_fit, ref candidate_score, ref candidate, ref candidate_idx);

                    if (candidate.IsSome)
                    {
                        if (bucket == 0) free_list_0.RemoveAtSwapBack(candidate_idx);
                        else if (bucket == 1) free_list_1.RemoveAtSwapBack(candidate_idx);
                        else free_list_2.RemoveAtSwapBack(candidate_idx);
                        return candidate;
                    }
                }
                return AllocIndex.NONE;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private unsafe AllocIndex NewNode()
            {
                AllocIndex idx = unused_nodes;
                if (idx.IsSome)
                {
                    Node* nodesPtr = (Node*)nodes.GetUnsafePtr();
                    unused_nodes = nodesPtr[idx.Index].next_sibling;
                    nodesPtr[idx.Index].generation++;
                    return idx;
                }

                int newIndex = nodes.Length;
                if (newIndex >= nodes.Capacity)
                {
                    nodes.Capacity = math.max(nodes.Capacity * 2, 64);
                }

                nodes.ResizeUninitialized(newIndex + 1);
                Node* newNodesPtr = (Node*)nodes.GetUnsafePtr();

                newNodesPtr[newIndex].generation = 0;
                newNodesPtr[newIndex].flags = (byte)NodeKind.Unused;
                return new AllocIndex((uint)newIndex);
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private unsafe void MarkNodeUnused(AllocIndex id, Node* nodesPtr)
            {
                nodesPtr[id.Index].Kind = NodeKind.Unused;
                nodesPtr[id.Index].next_sibling = unused_nodes;
                unused_nodes = id;
            }

            private void AddFreeRect(AllocIndex id, int2 sz)
            {
                int bucket = FreeListForSize(small_size_threshold, large_size_threshold, sz);
                var candidate = new FreeCandidate { id = id, size = sz };

                if (bucket == 0) free_list_0.Add(candidate);
                else if (bucket == 1) free_list_1.Add(candidate);
                else free_list_2.Add(candidate);
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private unsafe void MergeSiblings(AllocIndex nodeIdx, AllocIndex nextIdx, Orientation orientation, Node* nodesPtr)
            {
                int2 merge_size = nodesPtr[nextIdx.Index].rect.Size;

                if (orientation == Orientation.Horizontal)
                    nodesPtr[nodeIdx.Index].rect.max.x += merge_size.x;
                else
                    nodesPtr[nodeIdx.Index].rect.max.y += merge_size.y;

                AllocIndex next_next = nodesPtr[nextIdx.Index].next_sibling;
                nodesPtr[nodeIdx.Index].next_sibling = next_next;

                if (next_next.IsSome)
                {
                    nodesPtr[next_next.Index].prev_sibling = nodeIdx;
                }

                MarkNodeUnused(nextIdx, nodesPtr);
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private unsafe AllocId GetAllocId(AllocIndex index)
            {
                Node* nodesPtr = (Node*)nodes.GetUnsafePtr();
                uint gen = nodesPtr[index.Index].generation;
                return new AllocId(index.value + (gen << 24));
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private AllocIndex GetIndex(AllocId id)
            {
                return new AllocIndex(id.value & IDX_MASK);
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int FreeListForSize(int small, int large, int2 size)
            {
                if (size.x >= large || size.y >= large) return 2;
                if (size.x >= small || size.y >= small) return 1;
                return 0;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static void AdjustSize(int alignment, ref int size)
            {
                if (alignment <= 1) return;
                int rem = size % alignment;
                if (rem > 0) size += alignment - rem;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int SafeArea(Rectangle rect)
            {
                long area = (long)rect.Width * rect.Height;
                return area > int.MaxValue ? int.MaxValue : (int)area;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static GuillotineResult GuillotineRect(Rectangle chosen_rect, int2 requestedSize, Orientation default_orientation)
            {
                Rectangle right = new Rectangle(chosen_rect.min + new int2(requestedSize.x, 0), new int2(chosen_rect.max.x, chosen_rect.min.y + requestedSize.y));
                Rectangle bottom = new Rectangle(chosen_rect.min + new int2(0, requestedSize.y), new int2(chosen_rect.min.x + requestedSize.x, chosen_rect.max.y));

                int2 chosenSize = chosen_rect.Size;
                if (requestedSize.x == chosenSize.x && requestedSize.y == chosenSize.y)
                {
                    return new GuillotineResult { splitRect = Rectangle.Zero(), leftoverRect = Rectangle.Zero(), orientation = default_orientation };
                }
                else if (SafeArea(right) > SafeArea(bottom))
                {
                    return new GuillotineResult { leftoverRect = bottom, splitRect = new Rectangle(right.min, new int2(right.max.x, chosen_rect.max.y)), orientation = Orientation.Horizontal };
                }
                else
                {
                    return new GuillotineResult { leftoverRect = right, splitRect = new Rectangle(bottom.min, new int2(chosen_rect.max.x, bottom.max.y)), orientation = Orientation.Vertical };
                }
            }
        }
    }
}