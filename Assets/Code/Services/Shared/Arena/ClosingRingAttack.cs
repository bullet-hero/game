using BH.SDK;
using BH.SDK.Models.Primitives;
using BH.Shared;
using BH.SDK.Transforms;
using Unity.Mathematics;

namespace BH.Services.Shared.Arena
{
    // The one attack with no walking answer: the rim sweeps every point, so the only exit is a dash INWARD
    // (the whole dash is invulnerable). Not tuned to outrun the avatar.
    // Docs/Issues/MENU_BACKGROUND_HISTORY.md

    /// <summary> A ring expanding past the screen edge, leaving a dash inward as the only way out. </summary>
    public sealed class ClosingRingAttack : IArenaAttack
    {
        private readonly ArenaAttackTuning _tuning;
        private readonly float _rimSpeed;
        private readonly float _overshoot;

        public ClosingRingAttack(in ArenaAttackTuning tuning, float rimSpeed, float overshoot)
        {
            _tuning = tuning;
            _rimSpeed = math.max(0.1f, rimSpeed);
            _overshoot = math.max(1f, overshoot);
        }

        public int MaxHazardsPerWave => 1;

        public void Emit(IHazardSpawner spawner, in ArenaAttackContext context)
        {
            if (context.FreeCapacity <= 0) return;

            var random = context.CreateRandom();
            var half = context.Camera.HalfFullSize;

            // Centred near the middle, so no corner is a hiding place: an off-centre ring reaches one
            // edge long before the opposite one and turns into an ordinary wall to walk away from.
            var jitter = half * CentreJitter;
            var centre = new float2(
                random.NextFloat(-jitter.x, jitter.x),
                random.NextFloat(-jitter.y, jitter.y));

            // Past the far corner from wherever the centre landed, so the rim really does sweep the
            // whole arena rather than stopping short of one side.
            var reach = math.length(half) + math.length(centre);
            var end = new float2(reach * 2f * _overshoot);

            // A thin rung: the band's thickness scales with the object, so at screen size anything
            // fatter is a wall several avatars deep and the dash cannot clear it.
            var transform = new RectTransform2D(centre, VolleyAttack.HazardLayer, 0f, float2.zero,
                defaults.scale, VolleyAttack.Centre, VolleyAttack.Centre, defaults.pivot);

            var hazard = new ArenaHazard
            {
                Velocity = float2.zero,
                AngularVelocity = 0f,
                SizeStart = float2.zero,
                SizeEnd = end,
                Age = 0f,
                // The rim travels `reach * overshoot` over this, which is what makes the speed above
                // an absolute one rather than a duration that changes meaning with the arena size.
                Life = reach * _overshoot / _rimSpeed,
                Alive = true,
            };

            spawner.TrySpawn(ShapeId.Circle.T16, ShapeId.Circle.T16, transform, _tuning.Color, hazard);
        }

        /// <summary> How far off centre the ring may be born, as a fraction of the half-extent. </summary>
        private const float CentreJitter = 0.15f;
    }
}
