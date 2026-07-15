using System.Runtime.CompilerServices;

namespace BH.Core.Models.Primitives
{
    public static class FrameIndex
    {
        // FrameIndex - a runtime-only temporary index (not a stable id, just direct indexation
        // into per-frame render buffers). Reassigned every runtime, used for rendering instances
        // in frame context only.

        public const int Invalid = -1;
        public const int Camera = 0;

        // Index 0 is reserved for the camera slot - only applies to object (rect) instances.
        // Textures, effects and texts don't reserve anything, so they use the regular frame index directly.
        public const int Reserved = 1;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsReserved(int frameIndex) => frameIndex < Reserved;
    }
}