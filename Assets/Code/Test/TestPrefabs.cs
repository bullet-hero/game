using BH.SDK.Models;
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
    // An override addresses a keyframe and carries the whole PosKey; a path INTO a polymorphic value
    // ("pos[0].vec2.x") is not representable (MODIFICATION_FIELD_IDS_HISTORY.md, A2).
    public class TestPrefabs : MonoBehaviour
    {
        public int field = ModificationFields.Positions;
        public int index;
        public float x = 321f;
        public float y = 654f;

        [Button]
        private void Test()
        {
            var obj = new RectObject();
            obj.Positions.Add(new PosKey(new Vector2Value(1f, 2f), 123));
            Debug.Log(Describe(obj.Positions[0].Pos));

            var replacement = new PosKey(new Vector2Value(x, y), 123);
            var applied = obj.Apply(new Modification(
                new ModificationKey(new ObjectId(123), field, index), replacement));

            Debug.Log($"applied: {applied}");
            Debug.Log(Describe(obj.Positions[0].Pos));
        }

        private static string Describe(IVector2 value)
        {
            return value is Vector2Value plain ? $"({plain.X}, {plain.Y})" : value.GetModelType().ToString();
        }
    }
}