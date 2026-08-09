using Unity.Mathematics;
using UnityEngine;

namespace BH.Shared.Extensions
{
    public static class UnityValuesExtensions
    {
        // Takes its interpolants instead of drawing them: a parameterless overload calling
        // UnityEngine.Random used to live here, and it was the last place in the runtime stack that
        // could produce an unreproducible number behind a caller's back. Whoever wants randomness
        // now has to say where it comes from - HashRandom for anything a level replays.
        public static Vector2 Random(this Rect rect, float xt, float yt)
        {
            var x = math.lerp(rect.xMin, rect.xMax, xt);
            var y = math.lerp(rect.yMin, rect.yMax, yt);
            return new Vector2(x, y);
        }
        public static Vector2 Unlerp(this Rect rect, Vector2 position)
        {
            var x = math.unlerp(rect.xMin, rect.xMax, position.x);
            var y = math.unlerp(rect.yMin, rect.yMax, position.y);
            return new Vector2(x, y);
        }
    }
}