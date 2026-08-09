using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Utils;
using NaughtyAttributes;
using UnityEngine;

namespace Test
{
    public class TestPrefabs : MonoBehaviour
    {
        public string path = "pos[0].vec2.x";
        
        [Button]
        private void Test()
        {
            var obj = new RectObject();
            obj.Positions.Add(new PosKey(new Vector2Value(1f, 2f), 123));
            Debug.Log(Describe(obj.Positions[0].Pos));

            obj.Apply(new Modification(new ObjectId(123), path, 321));
            Debug.Log(Describe(obj.Positions[0].Pos));
        }

        private static string Describe(IVector2 value)
        {
            return value is Vector2Value plain ? $"({plain.X}, {plain.Y})" : value.GetModelType().ToString();
        }
    }
}