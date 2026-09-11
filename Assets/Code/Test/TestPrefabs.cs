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
    // WHAT THIS PROBE USED TO DO IS NO LONGER REPRESENTABLE, and that is the change rather than a
    // regression: it addressed "pos[0].vec2.x", a path descending INTO a polymorphic value, which
    // the reflective walk resolved and the field-id address deliberately cannot. An override now
    // addresses the keyframe itself and carries the whole PosKey as its value, which is the same
    // capability at coarser granularity - see MODIFICATION_FIELD_IDS_HISTORY.md's A2.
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