using BH.SDK;
using BH.SDK.Models.Primitives;
using BH.Shared;
using BH.SDK.Transforms;
using Unity.Mathematics;

namespace BH.Services.Shared.Arena
{
    // The only preset that aims, so the slowest: the arena's bot is REACTIVE (ReflexProfile.MenuArena) and
    // needs travel time to dodge. Aims at where the avatar IS, never leads it. MENU_BACKGROUND_HISTORY.md

    /// <summary> A small burst fired from the arena's edge toward the avatar. </summary>
    public sealed class AimedAttack : IArenaAttack
    {
        private readonly ArenaAttackTuning _tuning;
        private readonly int _count;
        private readonly float _speed;

        public AimedAttack(in ArenaAttackTuning tuning, int count, float speed)
        {
            _tuning = tuning;
            _count = math.max(1, count);
            _speed = math.max(0.1f, speed);
        }

        public int MaxHazardsPerWave => _count;

        public void Emit(IHazardSpawner spawner, in ArenaAttackContext context)
        {
            var random = context.CreateRandom();
            var half = context.Camera.HalfFullSize;
            var margin = _tuning.HazardSize;

            var count = math.min(_count, context.FreeCapacity);
            if (count <= 0) return;

            var size = new float2(_tuning.HazardSize);

            // One origin for the whole burst, fanned by a small angle: several independent aims at
            // one point converge into a wall around the avatar, which is the one shape it cannot
            // leave.
            var angle = random.NextFloat(0f, 2f * math.PI);
            math.sincos(angle, out var sin, out var cos);
            var origin = new float2(cos * (half.x + margin), sin * (half.y + margin));

            var toAvatar = context.AvatarPosition - origin;
            var distance = math.length(toAvatar);
            if (distance < math.EPSILON) return;

            var forward = toAvatar / distance;
            var spread = math.radians(FanDegrees);

            // The distance it has to cover to leave the far side, which is what its lifetime is
            // measured against - an aimed shot is fired inward from an edge, so it crosses more than
            // the distance to its target.
            var life = (distance + math.length(half)) / _speed;

            for (var i = 0; i < count; i++)
            {
                // Symmetric fan: one straight at it, the rest evenly either side.
                var offset = count == 1 ? 0f : (i - (count - 1) * 0.5f) * spread;
                math.sincos(offset, out var os, out var oc);
                var direction = new float2(forward.x * oc - forward.y * os,
                    forward.x * os + forward.y * oc);

                var transform = new RectTransform2D(origin, VolleyAttack.HazardLayer, 0f, size,
                    defaults.scale, VolleyAttack.Centre, VolleyAttack.Centre, defaults.pivot);

                var hazard = new ArenaHazard
                {
                    Velocity = direction * _speed,
                    AngularVelocity = 0f,
                    SizeStart = size,
                    SizeEnd = size,
                    Age = 0f,
                    Life = life,
                    Alive = true,
                };

                if (!spawner.TrySpawn(ShapeId.Square.Fill, ShapeId.Square.Fill, transform,
                        _tuning.Color, hazard)) return;
            }
        }

        private const float FanDegrees = 9f;
    }
}
