using System.Runtime.CompilerServices;
using Unity.Mathematics;

namespace BH.Shared.Utils
{
    // A hash, not a generator: there is no state to advance and no order to preserve, so the same
    // inputs give the same number from any thread, any job, any frame, in any order. That is the
    // whole requirement for level randomness - every value is addressed by what the author typed
    // (seed, frame, layer, start frame, which track, which channel), never by how many values were
    // drawn before it.
    //
    // This replaces sampling FastNoise.GetWhiteNoise, which was already a hash underneath but took
    // float coordinates (bit-cast through BitConverter.DoubleToInt64Bits) and carried a seed field,
    // so callers had to spend argument POSITIONS to separate channels - hence the six
    // GetWhiteNoise_XPlus/YPlus/ZMinus/... permutations that used to live in Core's NoiseUtils.
    // Here the channel is just another input.
    //
    // Mixing is xxHash32's, which is public domain and fully specified by its own constants: the
    // same seed yields the same numbers forever, on every runtime and every platform, exactly like
    // the SDK's GeneratorRandom promises for authoring-time generators.

    /// <summary>
    /// Stateless deterministic hash used to resolve every random-tagged value at playback time.
    /// </summary>
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public static class HashRandom
    {
        private const uint Prime1 = 2654435761u;
        private const uint Prime2 = 2246822519u;
        private const uint Prime3 = 3266489917u;
        private const uint Prime4 = 668265263u;

        /// <summary> Hash of five authored coordinates plus a per-value channel. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint Hash(uint seed, int a, int b, int c, int d, int channel)
        {
            unchecked
            {
                var hash = seed + Prime1;
                hash = Mix(hash, (uint)a);
                hash = Mix(hash, (uint)b);
                hash = Mix(hash, (uint)c);
                hash = Mix(hash, (uint)d);
                hash = Mix(hash, (uint)channel);
                return Avalanche(hash);
            }
        }

        /// <summary> Uniform in [0, 1) - the 24 top bits, same conversion as the SDK's GeneratorRandom. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float ToFloat01(uint hash) => (hash >> 8) * (1f / 16777216f);

        /// <summary> Uniform in [-1, 1). </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float ToFloatM11(uint hash) => ToFloat01(hash) * 2f - 1f;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static uint Mix(uint hash, uint value)
        {
            unchecked
            {
                hash += value * Prime2;
                hash = math.rol(hash, 13);
                hash *= Prime3;
                return hash;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static uint Avalanche(uint hash)
        {
            unchecked
            {
                hash ^= hash >> 15;
                hash *= Prime4;
                hash ^= hash >> 13;
                hash *= Prime1;
                hash ^= hash >> 16;
                return hash;
            }
        }
    }
}
