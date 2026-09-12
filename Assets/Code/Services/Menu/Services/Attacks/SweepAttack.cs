using BH.SDK;
using BH.SDK.Models.Primitives;
using BH.Services.Menu.Models;
using BH.Shared;
using BH.SDK.Transforms;
using Unity.Mathematics;

namespace BH.Services.Menu.Services.Attacks
{
    // A bar turning about one end. It is the one preset whose motion is a rotation, and it costs
    // nothing extra for exactly the reason MenuHazard exists: angular velocity is a field on the same
    // entry every other hazard uses, so the same job moves it.
    //
    // The pivot is the bar's own END rather than its centre (pivot.x = 0), so `position` is the point
    // it turns about and the bar reaches out from there. A centre pivot would make it a propeller
    // with two arms, which is twice the hazard and half the escape.

    /// <summary> A long bar rotating slowly about one of its ends. </summary>
    public sealed class SweepAttack : IMenuAttack
    {
        private readonly MenuAttackTuning _tuning;
        private readonly float _thicknessScale;
        private readonly float _turnsPerLife;
        private readonly float _lifeSeconds;
        private readonly float _lengthScale;

        public SweepAttack(in MenuAttackTuning tuning, float thicknessScale, float turnsPerLife,
            float lifeSeconds, float lengthScale)
        {
            _tuning = tuning;
            _thicknessScale = math.max(0.1f, thicknessScale);
            _turnsPerLife = math.max(0.05f, turnsPerLife);
            _lifeSeconds = math.max(0.5f, lifeSeconds);
            _lengthScale = math.max(0.1f, lengthScale);
        }

        public int MaxHazardsPerWave => 1;

        public void Emit(IHazardSpawner spawner, in MenuAttackContext context)
        {
            if (context.FreeCapacity <= 0) return;

            var random = context.CreateRandom();
            var half = context.Camera.HalfFullSize;

            // Anchored on the frame's edge rather than in the middle: a bar turning about the centre
            // sweeps the whole arena and leaves nowhere to stand, while one hinged on the border
            // always leaves the opposite side open.
            var horizontal = random.NextBool();
            var sign = random.NextBool() ? 1f : -1f;
            var origin = horizontal
                ? new float2(sign * half.x, random.NextFloat(-half.y, half.y))
                : new float2(random.NextFloat(-half.x, half.x), sign * half.y);

            // Measured from the HINGE, which sits on the border - so reaching the opposite corner
            // takes the whole diagonal, not half of it, and anything shorter is a spoke in one corner
            // rather than a bar across the screen.
            var length = math.length(half) * _lengthScale;
            var size = new float2(length, _tuning.HazardSize * _thicknessScale);

            var startAngle = random.NextFloat(0f, 2f * math.PI);
            var life = _lifeSeconds;
            var direction = random.NextBool() ? 1f : -1f;

            var transform = new RectTransform2D(origin, VolleyAttack.HazardLayer, startAngle, size,
                defaults.scale, VolleyAttack.Centre, VolleyAttack.Centre, EndPivot);

            var hazard = new MenuHazard
            {
                Velocity = float2.zero,
                AngularVelocity = direction * _turnsPerLife * 2f * math.PI / life,
                SizeStart = size,
                SizeEnd = size,
                Age = 0f,
                Life = life,
                Alive = true,
            };

            spawner.TrySpawn(ShapeId.Square.Fill, ShapeId.Square.Fill, transform, _tuning.Color,
                hazard);
        }

        private static readonly float2 EndPivot = new(0f, 0.5f);
    }
}
