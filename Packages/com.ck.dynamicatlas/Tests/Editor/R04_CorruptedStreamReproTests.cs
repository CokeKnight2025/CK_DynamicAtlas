using System;
using System.Reflection;
using System.Threading;
using CK.DynamicAtlas.Runtime;
using CK.DynamicAtlas.Tests.Runtime;
using NUnit.Framework;
using Unity.Collections;
using UnityEngine;
using UnityEngine.TestTools;

namespace CK.DynamicAtlas.Tests.Editor
{
    /// <summary>
    /// T3 / R-04 缺陷复现：截断文件 / 越界 offset-length / 损坏 LZ4 被拒绝而非当作有效像素。
    ///
    /// 病灶锚点（评估报告 §R-04）：
    ///   AsyncPaddedStreamer.cs:127–156  不验证 Read 返回值是否达到 CompressedSize；
    ///                                   offset + CompressedSize 越界也未校验；
    ///                                   短读后的尾部垃圾字节被当有效像素上传。
    ///
    /// 期望的失败模式（摘掉 Ignore 后当前代码必失败）：
    ///   FakeSource 声明长度 16 字节，请求 offset=8 + CompressedSize=16（越界，需 24），
    ///   当前代码不校验直接 sas.Seek(8) + Read(16) → 实际只读到 8 字节，剩余 8 字节是
    ///   readBuffer 里的旧垃圾 → 仍走解压 / 拷贝路径，最终 _onDataReady 收到 ContainerSize>0
    ///   的「成功」结果 → 断言「应被拒绝（ContainerSize==0）」失败。
    ///
    /// 修复落地（越界校验 + 短读校验）后本用例转绿。
    /// 注：校验拒绝路径会 Debug.LogError（预期行为），用 LogAssert.Expect 预期，
    ///     否则 Unity Test Framework 把未处理的 Error 日志判为用例失败。
    /// </summary>
    [TestFixture]
    public class R04_CorruptedStreamReproTests
    {
        private static readonly MethodInfo UpdateMethod =
            typeof(AsyncPaddedStreamer).GetMethod("Update",
                BindingFlags.NonPublic | BindingFlags.Instance);

        private static readonly FieldInfo PendingCountField =
            typeof(AsyncPaddedStreamer).GetField("_pendingCount",
                BindingFlags.NonPublic | BindingFlags.Instance);

        [Test]
        public void R04_OutOfRangeRead_IsRejected_NotTreatedAsValidPixels()
        {
            // 构造真实数据 16 字节（1 个 block），但请求声明 offset=8, CompressedSize=16
            // → offset + length = 24 > GetLength()=16，属于越界读。
            var realData = new byte[16];
            for (int i = 0; i < realData.Length; i++) realData[i] = (byte)(i + 1);
            var fakeSource = new FakeStreamingSource(realData, declaredLength: 16,
                FakeStreamingSource.CorruptionMode.OutOfRange);

            var go = new GameObject("R04_OutOfRange");
            try
            {
                var streamer = go.AddComponent<AsyncPaddedStreamer>();
                streamer.Source = fakeSource;

                var cfg = ScriptableObject.CreateInstance<DynamicAtlasConfig>();
                cfg.useLZ4Compression = false; // 用非压缩路径，聚焦 IO 越界
                streamer.Init(cfg);

                var req = new AsyncPaddedStreamer.IORequest
                {
                    Id = 0,
                    FilePath = "fake_atlas",
                    Offset = 8,
                    CompressedSize = 16, // 8 + 16 = 24 > 16，越界
                    Width = 4,
                    Height = 4,
                    TotalFileSize = 16
                };

                int resultContainerSize = -1;
                bool callbackInvoked = false;
                var done = new ManualResetEventSlim(false);

                streamer.ProcessBatch(
                    new System.Collections.Generic.List<AsyncPaddedStreamer.IORequest> { req },
                    (id, containerSize, data) =>
                    {
                        resultContainerSize = containerSize;
                        callbackInvoked = true;
                        if (data.IsCreated) data.Dispose();
                    },
                    () => done.Set());

                // 驱动主线程 Update，直到 batch 完成（最多 3 秒）
                var sw = System.Diagnostics.Stopwatch.StartNew();
                while (!done.IsSet && sw.ElapsedMilliseconds < 3000)
                {
                    UpdateMethod.Invoke(streamer, null);
                    Thread.Sleep(10);
                }

                Assert.IsTrue(done.IsSet, "批处理未在 3 秒内完成");
                Assert.IsTrue(callbackInvoked, "onDataReady 未被回调");

                // 期望：越界读应被拒绝 → ContainerSize == 0（AsyncPaddedStreamer 错误路径约定）
                // 实际（修复前）：无越界校验，sas.Read 返回 8（<16）但代码不检查，
                //   仍走 NativeArray.Copy / MemCpy 路径，ContainerSize = NextPowerOfTwo(4) = 4
                // 预期校验拒绝路径的 Debug.LogError（InvalidDataException）
                LogAssert.Expect(LogType.Error,
                    new System.Text.RegularExpressions.Regex(@"\[AsyncPaddedStreamer\] IO Error.*Out-of-range"));
                Assert.AreEqual(0, resultContainerSize,
                    "R-04 复现：offset+length 越界的读请求未被拒绝，返回了 ContainerSize>0 的伪有效数据");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void R04_ShortRead_IsRejected_NotPaddedWithGarbage()
        {
            // 声明 32 字节但只提供 16 → Read 短读
            var realData = new byte[16];
            var fakeSource = new FakeStreamingSource(realData, declaredLength: 32,
                FakeStreamingSource.CorruptionMode.ShortRead);

            var go = new GameObject("R04_ShortRead");
            try
            {
                var streamer = go.AddComponent<AsyncPaddedStreamer>();
                streamer.Source = fakeSource;

                var cfg = ScriptableObject.CreateInstance<DynamicAtlasConfig>();
                cfg.useLZ4Compression = false;
                streamer.Init(cfg);

                var req = new AsyncPaddedStreamer.IORequest
                {
                    Id = 0,
                    FilePath = "fake_atlas",
                    Offset = 0,
                    CompressedSize = 32, // 声明 32，实际只有 16
                    Width = 8,
                    Height = 4,
                    TotalFileSize = 32
                };

                int resultContainerSize = -1;
                var done = new ManualResetEventSlim(false);

                streamer.ProcessBatch(
                    new System.Collections.Generic.List<AsyncPaddedStreamer.IORequest> { req },
                    (id, containerSize, data) =>
                    {
                        resultContainerSize = containerSize;
                        if (data.IsCreated) data.Dispose();
                    },
                    () => done.Set());

                var sw = System.Diagnostics.Stopwatch.StartNew();
                while (!done.IsSet && sw.ElapsedMilliseconds < 3000)
                {
                    UpdateMethod.Invoke(streamer, null);
                    Thread.Sleep(10);
                }

                Assert.IsTrue(done.IsSet, "批处理未在 3 秒内完成");
                // 预期短读拒绝路径的 Debug.LogError（InvalidDataException）
                LogAssert.Expect(LogType.Error,
                    new System.Text.RegularExpressions.Regex(@"\[AsyncPaddedStreamer\] IO Error.*Short read"));
                Assert.AreEqual(0, resultContainerSize,
                    "R-04 复现：短读（声明 32 实际 16）未被拒绝，尾部 16 字节垃圾被当有效像素");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }
}
