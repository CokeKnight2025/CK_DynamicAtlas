using System;
using Unity.Collections;
using Unity.Mathematics;

namespace CK.RuntimePacker
{
    public interface IBinPacker : IDisposable
    {
        bool Allocate(int width, int height, out int outX, out int outY, out uint allocId);

        // 批量分配接口，返回成功分配的数量。如果失败，对应的 outPositions 值为 (-1, -1)
        int AllocateBatch(NativeArray<int2> sizes, NativeArray<int2> outPositions, NativeArray<uint> outAllocIds);

        // 仅通过 allocId 释放
        void Free(uint allocId);

        void FreeAll();

        bool IsCreated { get; }

        // ==========================================
        // [新增] 占用量状态接口
        // ==========================================

        /// <summary>
        /// 返回图集的绝对像素面积占用百分比 (0.0f ~ 1.0f)
        /// </summary>
        float GetActualUsagePercentage();

        /// <summary>
        /// 返回剔除微小碎片化死区后的估算占用百分比 (0.0f ~ 1.0f)
        /// </summary>
        float GetEstimatedUsage();
    }
}