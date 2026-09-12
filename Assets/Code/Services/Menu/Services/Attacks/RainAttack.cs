using BH.SDK;
using BH.SDK.Models.Primitives;
using BH.Services.Menu.Models;
using BH.Shared;
using BH.SDK.Transforms;
using Unity.Mathematics;

namespace BH.Services.Menu.Services.Attacks
{
    // A scatter falling from the top edge. The stagger is in SPEED rather than in start time, and
    // that is the inframe constraint showing through: a hazard's whole motion is written from the
    // outside every frame, so there is no delayed start to author - a slower one simply arrives
    // later. It also reads better, since every hazard is visible from the moment the wave begins
    // instead of appearing out of nothing above the frame.

    /// <summary> Hazards falling from the top of the arena, spread out and arriving at different times. </summary>
    public sealed class RainAttack : IMenuAttack
    {
        private readonly MenuAttackTuning _tuning;
        private readonly int _count;
        private readonly float _speed;
        private readonly float _jitter;

        public RainAttack(in MenuAttackTuning tuning, int count, float speed, float jitter)
        {
            _tuning = tuning;
            _count = math.max(1, count);
            _speed = math.max(0.1f, speed);
            _jitter = math.clamp(jitter, 0f, 0.9f);
        }

        public int MaxHazardsPerWave => _count;

        public void Emit(IHazardSpawner spawner, in MenuAttackContext context)
        {
            // See VolleyAttack's own copy of this guard: FitAcross' "at least one" is an answer
            // about the SPAN and cannot double as the capacity check.
            if (context.FreeCapacity <= 0) return;

            var random = context.CreateRandom();
            var half = context.Camera.HalfFullSize;

            var span = half.x * 2f;
            var count = _tuning.FitAcross(span, math.min(_count, context.FreeCapacity));
            if (count <= 0) return;

            var margin = _tuning.HazardSize;
            var distance = (half.y + margin) * 2f;
            var size = new float2(_tuning.HazardSize);

            // One lane per hazard, one hazard per lane, placed anywhere inside its own lane: the
            // scatter is real but two of them can never end up in the same column.
            var lane = span / count;

            for (var i = 0; i < count; i++)
            {
                var laneStart = -half.x + i * lane;
                var x = random.NextFloat(laneStart, laneStart + lane - _tuning.HazardSize);

                var speed = _speed * random.NextFloat(1f - _jitter, 1f + _jitter);
                var position = new float2(x, half.y + margin);

                var transform = new RectTransform2D(position, VolleyAttack.HazardLayer, 0f, size,
                    defaults.scale, VolleyAttack.Centre, VolleyAttack.Centre, defaults.pivot);

                var hazard = new MenuHazard
                {
                    Velocity = new float2(0f, -speed),
                    AngularVelocity = 0f,
                    SizeStart = size,
                    SizeEnd = size,
                    Age = 0f,
                    Life = distance / speed * 1.15f,
                    Alive = true,
                };

                if (!spawner.TrySpawn(ShapeId.Square.Fill, ShapeId.Square.Fill, transform,
                        _tuning.Color, hazard)) return;
            }
        }
    }
}