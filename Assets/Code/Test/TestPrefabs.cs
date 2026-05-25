using BH.Core.Extensions;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Values;
using BH.SDK.Utils;
using NaughtyAttributes;
using Unity.Mathematics;
using UnityEngine;
using Object = BH.SDK.Models.Objects.Object;

namespace Test
{
    public class TestPrefabs : MonoBehaviour
    {
        public string path = "pos[0].vec2.x";
        
        [Button]
        private void Test()
        {
            var obj = new Object();
            obj.Positions.Add(new Pos(new Vector2Value(1f, 2f), Alignment.MiddleCenter, 123));
            Debug.Log(obj.Positions[0].Vector2.GetVector2());
            
            obj.Apply(new Modification(123, path, 321));
            Debug.Log(obj.Positions[0].Vector2.GetVector2());
        }
    }
}