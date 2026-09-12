using BH.SDK;
using BH.SDK.Models.Primitives;
using BH.Services.Menu.Models;
using BH.Shared;
using BH.SDK.Transforms;
using Unity.Mathematics;

namespace BH.Services.Menu.Services.Attacks
{
    // THE ONE ATTACK WITH NO WALKING ANSWER, and that is the whole of it. A ring grows from the middle
    // of the arena until it is bigger than the screen, so the rim sweeps every point there is: retreating
    // outward buys time and then runs out of arena. The only survivable move is to cross the rim
    // INWARD, and crossing a lethal rim is exactly what a dash is for - the whole dash is invulnerable
    // (AvatarController.dashInvulnerabilityTime covers dashTime), so the avatar passes through the band
    // and comes out in the empty middle.
    //
    // IT IS NOT TUNED TO OUTRUN THE AVATAR, and it does not need to be: the trap is the geometry, not
    // the speed. A rim faster than moveSpeed would only remove the seconds the bot needs to notice it,
    // and this arena's bot is reactive (see ReflexProfile.MenuArena) - it decides late by construction.
    // So the rim travels well under walking pace and the dash is still the only exit.
    //
    // Whether the bot actually takes it is PickReflexTargetJob's call, not this file's: being pinned
    // against the edge with the whole neighbourhood lethal and a wide clear region one dash away is
    // precisely the case DashGainThreshold and DashUrgency exist for. If it misjudges, a hit here costs
    // nothing - the arena is immortal - so this stays a spectacle rather than a promise.

    /// <summary> A ring expanding past the screen edge, leaving a dash inward as the only way out. </summary>
    public sealed class ClosingRingAttack : IMenuAttack
    {
        private readonly MenuAttackTuning _tuning;
        private readonly float _rimSpeed;
        private readonly float _overshoot;

        public ClosingRingAttack(in MenuAttackTuning tuning, float rimSpeed, float overshoot)
        {
            _tuning = tuning;
            _rimSpeed = math.max(0.1f, rimSpeed);
            _overshoot = math.max(1f, overshoot);
        }

        public int MaxHazardsPerWave => 1;

        public void Emit(IHazardSpawner spawner, in MenuAttackContext context)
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

            var hazard = new MenuHazard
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
