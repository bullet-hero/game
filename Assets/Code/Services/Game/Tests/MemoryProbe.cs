using System;
using UnityEngine.Profiling;

namespace BH.Services.Game.Tests
{
    // Four counters, each a different question (native, reserved, managed, heap); their meaning is in
    // Docs/Bots/README.md section 5. Editor-only: the Profiler counters are compiled out of players.

    /// <summary>
    /// One reading of what the process is holding, and the arithmetic to compare two of them.
    /// </summary>
    public readonly struct MemoryProbe
    {
        /// <summary> Bytes Unity's native allocators have handed out. </summary>
        public readonly long Native;

        /// <summary> Bytes those allocators hold from the OS. </summary>
        public readonly long Reserved;

        /// <summary> Bytes of the mono heap currently in use. </summary>
        public readonly long Managed;

        /// <summary> Bytes mono has reserved for its heap - the session's floor. </summary>
        public readonly long Heap;

        private MemoryProbe(long native, long reserved, long managed, long heap)
        {
            Native = native;
            Reserved = reserved;
            Managed = managed;
            Heap = heap;
        }

        public static MemoryProbe Take()
            => new(Profiler.GetTotalAllocatedMemoryLong(), Profiler.GetTotalReservedMemoryLong(),
                Profiler.GetMonoUsedSizeLong(), Profiler.GetMonoHeapSizeLong());

        /// <summary> The larger of each field, taken independently - a peak rather than a moment.
        /// The four do not peak together and pretending they do would hide whichever one is the
        /// problem. </summary>
        public static MemoryProbe Max(in MemoryProbe a, in MemoryProbe b)
            => new(Math.Max(a.Native, b.Native), Math.Max(a.Reserved, b.Reserved),
                Math.Max(a.Managed, b.Managed), Math.Max(a.Heap, b.Heap));

        /// <summary>
        /// One line per phase, every number relative to <paramref name="baseline"/>.
        /// </summary>
        public static string Report(string name, in MemoryProbe baseline, in MemoryProbe opened,
            in MemoryProbe peak, in MemoryProbe unloaded)
            => $"[mem] '{name}' baseline {Absolute(baseline)}\n" +
               $"[mem]   opened   {Delta(baseline, opened)}\n" +
               $"[mem]   peak     {Delta(baseline, peak)}\n" +
               $"[mem]   unloaded {Delta(baseline, unloaded)}";

        private static string Absolute(in MemoryProbe probe)
            => $"native {Mb(probe.Native)} | reserved {Mb(probe.Reserved)} " +
               $"| managed {Mb(probe.Managed)} | heap {Mb(probe.Heap)}";

        private static string Delta(in MemoryProbe from, in MemoryProbe to)
            => $"native {Signed(to.Native - from.Native)} | reserved {Signed(to.Reserved - from.Reserved)} " +
               $"| managed {Signed(to.Managed - from.Managed)} | heap {Signed(to.Heap - from.Heap)}";

        private static string Mb(long bytes) => $"{bytes / 1024d / 1024d,9:0.0} MB";

        private static string Signed(long bytes)
            => $"{(bytes < 0 ? "-" : "+")}{Math.Abs(bytes) / 1024d / 1024d,8:0.0} MB";
    }
}