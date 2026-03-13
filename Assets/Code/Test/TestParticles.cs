using System;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Test
{
    public class TestParticles : MonoBehaviour
    {
        public int VFXCount = 50;
        public TestPredictedVFX PrefabVFX;
        
        public float ZCoefficient = -0.01f;
        public Vector2 BorderX = new(-1, 1);
        public Vector2 BorderY = new(-1, 1);

        private TestPredictedVFX[] PrefabVFXArray;
        
        private void OnEnable()
        {
            PrefabVFXArray = new TestPredictedVFX[VFXCount];
            for (var i = 0; i < VFXCount; i++)
            {
                var x = Mathf.LerpUnclamped(BorderX.x, BorderX.y, Random.value);
                var y = Mathf.LerpUnclamped(BorderY.x, BorderY.y, Random.value);
                var z = i * ZCoefficient; // layers
                var position = new Vector3(x, y, z);
                PrefabVFXArray[i] = Instantiate(PrefabVFX, position, Quaternion.identity, transform);
                // auto start because of TestPredictedVFX
            }
        }

        private void OnDisable()
        {
            foreach (var vfx in PrefabVFXArray)
                Destroy(vfx.gameObject);
            PrefabVFXArray = null;
        }
    }
}