using System;
using UnityEngine;

namespace BH.Services.Root.Utils
{
    // Whether cpuMainThreadFrameTime holds the present wait differs by platform: on an Adreno phone it does
    // not, and main + wait is the whole CPU frame. Each frame says which by the sum that matches
    // cpuFrameTime.

    /// <summary> The main thread's own work in one frame, the present wait taken out. </summary>
    public static class FrameTimingWork
    {
        /// <summary> Milliseconds of main thread work in <paramref name="timing"/>. </summary>
        public static double CpuMs(in FrameTiming timing)
        {
            var main = Math.Max(0d, timing.cpuMainThreadFrameTime);
            var wait = Math.Max(0d, timing.cpuMainThreadPresentWaitTime);
            var frame = timing.cpuFrameTime;
            var holdsWait = Math.Abs(frame - main) <= Math.Abs(frame - (main + wait));
            return holdsWait ? Math.Max(0d, main - wait) : main;
        }
    }
}
