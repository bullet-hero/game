using Unity.Mathematics;
using UnityEngine;

namespace BH.Shared.Extensions
{
    public static class UnityValuesExtensions
    {
        public static Vector2 Random(this Rect rect)
        {
            var xt = UnityEngine.Random.value;
            var yt = UnityEngine.Random.value;
            var x = math.lerp(rect.xMin, rect.xMax, xt);
            var y = math.lerp(rect.yMin, rect.yMax, yt);
            return new Vector2(x, y);
        }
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