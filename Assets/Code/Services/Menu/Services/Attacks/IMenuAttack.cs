using BH.SDK.Models.Primitives;
using BH.Services.Menu.Models;
using BH.Shared.Transforms;
using Unity.Mathematics;

namespace BH.Services.Menu.Services.Attacks
{
    // THE SPAWNER IS AN ARGUMENT, NOT A FIELD OF THE CONTEXT, and the split is deliberate: the
    // context is what an attack READS - the camera it is placing itself in, where the avatar
    // currently stands, how much room is left, a seed - while the spawner is what it DOES. Keeping
    // them apart is what lets a test hand an attack a context and a recording spawner and assert on
    // the geometry without a level, a pool or a LevelState anywhere near it.

    /// <summary> What an attack may create. One call, one hazard. </summary>
    public interface IHazardSpawner
    {
        /// <summary> Adds one hazard, or returns false when the arena is at its cap. </summary>
        bool TrySpawn(ShapeId shapeId, ShapeId colliderId, in RectTransform2D transform,
            float4 color, in MenuHazard hazard);
    }

    // Everything here is expressed in the CAMERA's own frame: a hazard is parented to
    // ObjectId.Camera with its anchor at the centre, so `position` is a world-unit offset from that
    // centre and a velocity is world units per second. That is the same frame the reflex bot's
    // clearance field is built in, so a distance means one thing across the whole arena.

    /// <summary> What an attack reads to place itself. </summary>
    public readonly struct MenuAttackContext
    {
        /// <summary> This frame's camera. Its <see cref="RectTransform2D.HalfFullSize"/> is the arena's
        /// half-extent. </summary>
        public readonly RectTransform2D Camera;

        /// <summary> Where the avatar stands, as an offset from the camera centre. </summary>
        public readonly float2 AvatarPosition;

        /// <summary> How many hazards may still be spawned. Never negative. </summary>
        public readonly int FreeCapacity;

        /// <summary> This wave's own seed. Never zero - Unity.Mathematics.Random rejects it. </summary>
        public readonly uint Seed;

        public MenuAttackContext(in RectTransform2D camera, float2 avatarPosition,
            int freeCapacity, uint seed)
        {
            Camera = camera;
            AvatarPosition = avatarPosition;
            FreeCapacity = math.max(freeCapacity, 0);
            Seed = seed == 0u ? 1u : seed;
        }

        /// <summary> A generator seeded from this wave. </summary>
        public Random CreateRandom() => new(Seed);
    }

    /// <summary> One spawn pattern. Owns no motion at all - see <see cref="MenuHazard"/>. </summary>
    public interface IMenuAttack
    {
        /// <summary> How many hazards one wave of this attack needs at most. The director refuses to
        /// pick an attack the arena has no room for, which is what keeps the field from closing. </summary>
        int MaxHazardsPerWave { get; }

        /// <summary> Places one wave. </summary>
        void Emit(IHazardSpawner spawner, in MenuAttackContext context);
    }
}
