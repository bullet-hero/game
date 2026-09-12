using BH.SDK;
using BH.SDK.Models.Primitives;
using BH.Services.Menu.Models;
using BH.Shared;
using BH.SDK.Transforms;
using Unity.Mathematics;

namespace BH.Services.Menu.Services.Attacks
{
    // A HOLLOW RING GROWING FROM NOTHING, and the ideal hazard for a reactive dodger: the danger
    // field grows outward from under the avatar continuously, so leaving needs no lead time at all -
    // at every instant the correct move is simply "further from the centre", which is exactly what a
    // clearance field says. Every other preset asks the bot to be somewhere else by the time
    // something arrives; this one asks it to keep walking.
    //
    // THE CENTRE IS GENUINELY SAFE, and by construction rather than by intent: the collider is the
    // ring's own shape, so its triangles are the rim and nothing else, and
    // RasterizeClearanceGridJob's hollow branch measures it as such. A filled circle here would be a
    // different attack with the same picture.

    /// <summary> A ring expanding from a point. </summary>
    public sealed class BloomAttack : IMenuAttack
    {
        private readonly MenuAttackTuning _tuning;
        private readonly float _radiusFraction;
        private readonly float _clearance;
        private readonly float _rimSpeed;

        public BloomAttack(in MenuAttackTuning tuning, float radiusFraction, float clearance,
            float rimSpeed)
        {
            _tuning = tuning;
            _radiusFraction = math.clamp(radiusFraction, 0.1f, 1f);
            _clearance = math.max(0f, clearance);
            _rimSpeed = math.max(0.1f, rimSpeed);
        }

        public int MaxHazardsPerWave => 1;

        public void Emit(IHazardSpawner spawner, in MenuAttackContext context)
        {
            if (context.FreeCapacity <= 0) return;

            var random = context.CreateRandom();
            var half = context.Camera.HalfFullSize;

            // Centred away from the avatar, so the rim reaches it while it still has somewhere to go.
            // Sixteen tries and then give up: refusing to fire is a fine outcome, forcing a ring on
            // top of the avatar is not.
            var centre = float2.zero;
            var placed = false;
            for (var attempt = 0; attempt < PlacementAttempts; attempt++)
            {
                centre = new float2(
                    random.NextFloat(-half.x * 0.7f, half.x * 0.7f),
                    random.NextFloat(-half.y * 0.7f, half.y * 0.7f));

                if (math.distance(centre, context.AvatarPosition) < _clearance) continue;
                placed = true;
                break;
            }

            if (!placed) return;

            var diameter = math.cmin(half) * 2f * _radiusFraction;
            var end = new float2(diameter);

            var transform = new RectTransform2D(centre, VolleyAttack.HazardLayer, 0f, float2.zero,
                defaults.scale, VolleyAttack.Centre, VolleyAttack.Centre, defaults.pivot);

            var hazard = new MenuHazard
            {
                Velocity = float2.zero,
                AngularVelocity = 0f,
                SizeStart = float2.zero,
                SizeEnd = end,
                Age = 0f,
                // The ramp runs for the whole life, so the ring is still growing when it disappears -
                // it never sits at full size waiting to be walked around, which would read as a wall.
                // The life IS the rim speed: the radius travels diameter/2 over it.
                Life = diameter * 0.5f / _rimSpeed,
                Alive = true,
            };

            spawner.TrySpawn(ShapeId.Circle.T4, ShapeId.Circle.T4, transform, _tuning.Color, hazard);
        }

        private const int PlacementAttempts = 16;
    }
}
