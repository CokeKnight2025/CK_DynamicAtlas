# T2 work specification: test seams (TESTER)

> Claim this task as “T2 test seams” and read §3-T2 of the [coordination handbook](../2026-09-07-主控手册-多session协同_EN.md).
> This document defines the full implementation scope. Preserve default behavior.

## 0. Objective and constraints

- Give R-01/02/04/05 deterministic EditMode reproducers through injectable seams, independent of sleeps, random timing and real files.
- Acceptance constraints:
  1. Default each injection point to the existing production implementation.
  2. Preserve AtlasManager structure and the semantics of packing, streaming and repacking.
  3. Add interfaces and optional injection properties/fields while preserving existing member names and availability.
  4. Require clean core compilation and existing Demo behavior, including the Demo trigger skill.

## 1. Files

| File | Assembly | Purpose |
| --- | --- | --- |
| Runtime/DynamicAtlas/Scripts/Testing/IAtlasClock.cs | CK.DynamicAtlas.Runtime | Clock abstraction |
| Runtime/DynamicAtlas/Scripts/Testing/IStreamingSource.cs | CK.DynamicAtlas.Runtime | Byte source for controlled short, corrupt or delayed reads |
| Runtime/DynamicAtlas/Scripts/Testing/DefaultStreamingSource.cs | CK.DynamicAtlas.Runtime | Default adapter to CK.SAS.StreamingAssetStream |
| Tests/Runtime/FakeAtlasClock.cs and other doubles | CK.DynamicAtlas.Tests.Runtime | Controlled clock/streams for T3. T2 introduces the interfaces. |

> Include folderAsset metadata for Scripts/Testing and MonoImporter metadata matching nearby scripts.

## 2. Proposed interfaces

### 2.1 IAtlasClock for R-01 cache expiry

```csharp
namespace CK.DynamicAtlas.Runtime.Testing
{
    /// <summary>Monotonic clock in Stopwatch ticks, injectable for deterministic tests.</summary>
    public interface IAtlasClock
    {
        long GetTimestamp();                 // Equivalent to Stopwatch.GetTimestamp().
        long TicksFromSeconds(float seconds); // Seconds to clock ticks.
    }

    /// <summary>Default implementation backed by Stopwatch.</summary>
    public sealed class SystemAtlasClock : IAtlasClock
    {
        public static readonly SystemAtlasClock Instance = new SystemAtlasClock();
        public long GetTimestamp() => System.Diagnostics.Stopwatch.GetTimestamp();
        public long TicksFromSeconds(float seconds) =>
            (long)(seconds * System.Diagnostics.Stopwatch.Frequency);
    }
}
```

**ResidentBytesStreamer injection points**
- Add the instance property `public IAtlasClock Clock { get; set; } = SystemAtlasClock.Instance;`.
- Read Clock.GetTimestamp() in Update().
- Use the same clock for both LastAccessTick assignments in ProcessSingleRequestAsync.
- R-01 arises because _releaseTicks stays zero. T2 introduces the clock. F1 assigns the duration. Advance a fake clock to test eviction and verify the 30-second threshold with the fix.

### 2.2 IStreamingSource for R-04 truncation, corruption and invalid ranges

```csharp
namespace CK.DynamicAtlas.Runtime.Testing
{
    /// <summary>Open a seekable, read-only byte stream by path.</summary>
    public interface IStreamingSource
    {
        /// <summary>Open a read-only stream whose length agrees with GetLength.</summary>
        System.IO.Stream Open(string path);
        /// <summary>Total length in bytes for this path.</summary>
        long GetLength(string path);
        /// <summary>Whether readable data exists at this path.</summary>
        bool Exists(string path);
    }
}
```

Implement DefaultStreamingSource with CK.SAS.StreamingAssetStream. Return a Stream or Read/Seek adapter from Open and delegate length and existence queries.

**Source injection**
- Add `public IStreamingSource Source { get; set; } = DefaultStreamingSource.Instance;` to ResidentBytesStreamer. Open through Source.Open(req.FilePath) and validate req.TotalFileSize using Source.GetLength while preserving default behavior.
- Make the equivalent change to the streams dictionary in AsyncPaddedStreamer.

For R-04, inject a short read, invalid LZ4 bytes or a reported length smaller than offset + length. Assert a failed load.

## 3. Member-level changes

| Class | Existing access | Replacement |
| --- | --- | --- |
| ResidentBytesStreamer | Stopwatch in Update and two timestamps in ProcessSingleRequestAsync | Clock.GetTimestamp(), plus Clock and Source properties |
| ResidentBytesStreamer | new StreamingAssetStream(req.FilePath) | Source.Open(req.FilePath) |
| AsyncPaddedStreamer | streams[req.FilePath] = new StreamingAssetStream(...) | Source.Open(...), plus Source property |
| AtlasDataLoader | Direct manifest/file reads | Inject Source if safe. Otherwise retain the path and document why. |

> List any deferred injection points and reasons in the completion report.

## 4. Acceptance criteria

1. Library/ScriptAssemblies/CK.DynamicAtlas.Runtime.dll has a fresh timestamp and the Console contains zero errors.
2. Interface scripts, folderAsset and MonoImporter metadata exist.
3. T1 tests run with filter CK.DynamicAtlas.Tests, nonzero executed and zero failed.
4. A small EditMode InjectionSmokeTests case checks default Clock/Source implementations and ResidentBytesStreamer.Clock == SystemAtlasClock.Instance.
5. Record T2 in the unreleased changelog, tick the handbook's §6 status table and append progress to [the log](../plan_EN.md).

## 5. Later packages

- T3 owns the R-01/02/04/05 reproducers.
- F1 owns _releaseTicks assignment and configuration snapshots.
- Leave GuillotierePacker and RectPacker unchanged. T1 covers contracts, T3 reproduces R-07.

## 6. Completion report format

```
T2 complete
- New files: <list>
- Injection points: <class.member list>
- Deferred injection points and reasons: <if any>
- Evidence: clean compile / T1 filtered run X/X / InjectionSmokeTests pass
- Changelog, status table and progress log updated
```
