using BHSDK.Models.Enum;
using BHSDK.Models.Keyframes;
using BHSDK.Models.Objects;
using BHSDK.Models.Values;
using BHSDK.Models.Values.Vectors;
using BHSDK.Utils;
using Core.Extensions;
using NaughtyAttributes;
using Unity.Mathematics;
using UnityEngine;
using Object = BHSDK.Models.Objects.Object;

namespace Test
{
    public class TestPrefabs : MonoBehaviour
    {
        public string path = "pos[0].vec2.x";
        
        [Button]
        private void Test()
        {
            var obj = new Object();
            obj.Positions.Add(new Pos(123, EaseType.Linear, new Vector2Value(1f, 2f), Alignment.MiddleCenter));
            Debug.Log(obj.Positions[0].Vector2.GetVector2());
            
            obj.Apply(new Modification(123, path, 321));
            Debug.Log(obj.Positions[0].Vector2.GetVector2());
        }
    }
}