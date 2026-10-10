using Unity.Mathematics;

namespace BH.Services.Shared.Arena
{
    // Pacing only, no UnityEngine: deltaTime is an argument so the real decision is testable.
    // The concurrency cap is HARD: a reactive bot cannot thread a gap that needs timing.

    /// <summary> Decides when the next wave fires and which attack it is. </summary>
    public sealed class ArenaAttackDirector
    {
        private readonly int _maxConcurrent;
        private readonly float _minGap;
        private readonly int _attackCount;

        private Random _random;
        private float _sinceLast;

        public ArenaAttackDirector(uint seed, int maxConcurrent, float minGap, int attackCount)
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