using System;
using Unity.Collections;
using Unity.Mathematics;

namespace CK.RuntimePacker
{
    public interface IBinPacker : IDisposable
    {
        bool Allocate(int width, int height, out int outX, out int outY, out uint allocId);

        // 新增：批量分配接口，返回成功分配的数量。如果失败，对应的 outPositions 值为 (-1, -1)
        int AllocateBatch(NativeArray<int2> sizes, NativeArray<int2> outPositions, NativeArray<uint> outAllocIds);

        // 改造：仅通过 allocId 释放
        void Free(uint allocId);

        void FreeAll();

        bool IsCreated { get; }
    }
}