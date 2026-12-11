using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

namespace CK.DynamicAtlas.Runtime
{
    /// <summary>
    /// Opt-in capture of newly queued regions. Read after all callbacks finish.
    /// Times use one monotonic clock relative to capture creation. A missing stage is -1.
    /// </summary>
    [Serializable]
    public sealed class AtlasLoadProfile
    {
        private readonly long _start = Stopwatch.GetTimestamp();
        public readonly int StartFrame = Time.frameCount;
        public List<Load> loads = new List<Load>();
        public double ElapsedMs => MillisecondsSince(_start);

        private static double MillisecondsSince(long start) =>
            (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;

        internal Load Enqueue(string atlas, string sprite)
        {
            var load = new Load(_start) { atlas = atlas, sprite = sprite, queuedMs = ElapsedMs };
            loads.Add(load);
            return load;
        }

        [Serializable]
        public sealed class Load
        {
            private readonly long _start;
            private long _applyStart;
            public string atlas, sprite, source;
            public int batch, dispatchFrame = -1, uploadFrame = -1, assembledFrame = -1;
            public int effectiveBytes, submittedBytes;
            public double queuedMs, dispatchMs = -1, readMs = -1, decodedMs = -1;
            public double uploadMs = -1, applyDurationMs = -1, assembledMs = -1;

            internal Load(long start) => _start = start;

            internal void Dispatch(int id)
            {
                batch = id;
                dispatchFrame = Time.frameCount;
                dispatchMs = MillisecondsSince(_start);
            }

            internal void SetSource(bool resident, int bytes)
            {
                source = resident ? "Resident" : "Stream";
                effectiveBytes = bytes;
            }

            // Worker thread only. The result queue publishes these writes to the main thread.
            internal void ReadComplete(bool cached = false)
            {
                if (cached) source = "ResidentCache";
                readMs = MillisecondsSince(_start);
            }

            internal void Decoded() => decodedMs = MillisecondsSince(_start);

            internal void BeginApply()
            {
                uploadFrame = Time.frameCount;
                uploadMs = MillisecondsSince(_start);
                _applyStart = Stopwatch.GetTimestamp();
            }

            internal void EndApply(int bytes)
            {
                applyDurationMs = MillisecondsSince(_applyStart);
                submittedBytes = bytes;
            }

            internal void Assembled()
            {
                assembledFrame = Time.frameCount;
                assembledMs = MillisecondsSince(_start);
            }
        }
    }
}
