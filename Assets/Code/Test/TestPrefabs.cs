using BHSDK.Models.Enum;
using BHSDK.Models.Keyframes;
using BHSDK.Models.Objects;
using BHSDK.Models.Values;
using BHSDK.Models.Values.Vectors;
using BHSDK.Utils;
using NaughtyAttributes;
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
            obj.Pos.Add(new Pos(123, EaseType.Linear, new Vector2Value(1f, 2f), Alignment.MiddleCenter));
            Debug.Log(obj.Pos[0].Vector2.Get());
            
            obj.Apply(new Modification(123, path, 321));
            Debug.Log(obj.Pos[0].Vector2.Get());
        }
    }
}