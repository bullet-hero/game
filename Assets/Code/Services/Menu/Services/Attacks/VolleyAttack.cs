using BH.SDK;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Services.Menu.Models;
using BH.Shared;
using BH.SDK.Transforms;
using Unity.Mathematics;

namespace BH.Services.Menu.Services.Attacks
{
    // A line of hazards crossing the arena from one edge to the opposite one. The simplest thing that
    // is still a real dodge, and the one every other preset is a variation of: it comes from a
    // direction the bot can leave in one move, it never closes (the count is thinned to fit rather
    // than packed), and it arrives slowly enough that "away from it now" is still away from it when
    // it gets there.

    /// <summary> A wave of hazards travelling across the arena in one direction. </summary>
    public sealed class VolleyAttack : IMenuAttack
    {
        private readonly MenuAttackTuning _tuning;
        private readonly int _count;
        private readonly float _speed;

        public VolleyAttack(in MenuAttackTuning tuning, int count, float speed)
        {
            _tuning = tuning;
            _count = math.max(1, count);
            _speed = math.max(0.1f, speed);
        }

        public int MaxHazardsPerWave => _count;

        public void Emit(IHazardSpawner spawner, in MenuAttackContext context)
        {
            // The same guard the four single-hazard presets open with, and it cannot be left to the
            // count below: FitAcross promises AT LEAST ONE - which is the right answer to "how many
            // fit across this span" and the wrong one to "how many may be spawned", so a free
            // capacity of zero came back out of it as one.
            if (context.FreeCapacity <= 0) return;

            var random = context.CreateRandom();
            var half = context.Camera.HalfFullSize;

            var horizontal = random.NextBool();
            var fromPositive = random.NextBool();
            var sign = fromPositive ? 1f : -1f;

            // Along = the axis it travels; across = the one it is spread over.
            var alongHalf = horizontal ? half.x : half.y;
            var acrossHalf = horizontal ? half.y : half.x;

            // Born a whole hazard outside the frame, so it enters rather than appearing.
            var margin = _tuning.HazardSize;
            var start = sign * (alongHalf + margin);
            var distance = (alongHalf + margin) * 2f;
            var velocity = horizontal
                ? new float2(-sign * _speed, 0f)
                : new float2(0f, -sign * _speed);

            var span = acrossHalf * 2f;
            var count = _tuning.FitAcross(span, math.min(_count, context.FreeCapacity));
            if (count <= 0) return;

            // An even lay-out with a random phase rather than random positions: random ones clump,
            // and a clump is exactly the closed gap this is thinned to avoid.
            var step = span / count;
            var phase = random.NextFloat(0f, step);

            var size = new float2(_tuning.HazardSize);

            for (var i = 0; i < count; i++)
            {
                var across = -acrossHalf + phase + i * step;
                var position = horizontal ? new float2(start, across) : new float2(across, start);

                var transform = new RectTransform2D(position, HazardLayer, 0f, size,
                    defaults.scale, Centre, Centre, defaults.pivot);

                var hazard = new MenuHazard
                {
                    Velocity = velocity,
                    AngularVelocity = 0f,
                    SizeStart = size,
                    SizeEnd = size,
                    Age = 0f,
                    // Outlives the crossing by a margin, so nothing is taken off screen mid-flight.
                    Life = distance / _speed * 1.15f,
                    Alive = true,
                };

                if (!spawner.TrySpawn(ShapeId.Square.Fill, ShapeId.Square.Fill, transform,
                        _tuning.Color, hazard)) return;
            }
        }

        internal static readonly float2 Centre = new(0.5f, 0.5f);

        // ABOVE THE AVATAR'S OWN BAND, and camera-parented. It was zero, i.e. the floor of the
        // (0, 1) band AvatarInitData reserves, so every hazard drew BEHIND the thing it is aimed at -
        // the one pair on this screen whose draw order carries meaning, since a bullet the avatar
        // hides is a hit nobody saw coming. FirstLayerAbovePlayer is that band's upper edge and the
        // same constant level content is measured against, so the arena cannot drift off it.
        internal const float HazardLayer = ValueRules.FirstLayerAbovePlayer;
    }
}