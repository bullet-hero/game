using Unity.Mathematics;

namespace BH.Services.Menu.Services.Attacks
{
    // The pacing, and nothing else. It owns no hazards, reads no camera and never touches UnityEngine
    // - deltaTime arrives as an argument, which is exactly what makes it testable: ten thousand ticks
    // of the real decision run in a plain EditMode test with no level, no scope and no clock.
    //
    // THE CONCURRENCY CAP IS HARD, NOT A TENDENCY. The arena's bot is reactive (see
    // ReflexProfile.MenuArena), so it cannot thread a gap that needs timing; a moment where every
    // route is covered is not a hard moment, it is an unfair one. The gap between waves is the same
    // argument in time rather than in space.

    /// <summary> Decides when the next wave fires and which attack it is. </summary>
    public sealed class MenuAttackDirector
    {
        private readonly int _maxConcurrent;
        private readonly float _minGap;
        private readonly int _attackCount;

        private Random _random;
        private float _sinceLast;

        public MenuAttackDirector(uint seed, int maxConcurrent, float minGap, int attackCount)
        {
            _maxConcurrent = math.max(1, maxConcurrent);
            _minGap = math.max(0f, minGap);
            _attackCount = math.max(1, attackCount);
            _random = new Random(seed == 0u ? 1u : seed);

            // Born ready: the arena should have something on screen the moment it opens rather than
            // one gap after it.
            _sinceLast = _minGap;
        }

        /// <summary> Seconds since the last wave fired. </summary>
        public float SinceLast => _sinceLast;

        /// <summary>
        /// Advances the clock by <paramref name="deltaTime"/> and reports whether a wave should fire
        /// now, given how many hazards are still in the air.
        /// </summary>
        public bool Advance(float deltaTime, int liveHazards, out int attackIndex)
        {
            attackIndex = -1;
            _sinceLast += deltaTime;

            // Counted in HAZARDS rather than in waves, because that is what the arena is crowded by:
            // one Rain is seven objects and one Bloom is one, so a cap on waves would let the field
            // close while the count still looked healthy.
            if (liveHazards >= _maxConcurrent) return false;
            if (_sinceLast < _minGap) return false;

            _sinceLast = 0f;
            attackIndex = _random.NextInt(0, _attackCount);
            return true;
        }

        /// <summary> A seed for the wave just picked. Never zero. </summary>
        public uint NextSeed()
        {
            var seed = _random.NextUInt();
            return seed == 0u ? 1u : seed;
        }
    }
}