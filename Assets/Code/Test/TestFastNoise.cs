using System;
using UnityEngine;
using Utils;

namespace Code.Test
{
    public class TestFastNoise : MonoBehaviour
    {
        public int index;
        public Vector2 BorderX = new(-1, 1);
        public Vector2 BorderY = new(-1, 1);
        private FastNoise _noise = new(1337);

        private void Update()
        {
            var lerpX = _noise.GetWhiteNoise(index, 0f) / 2f + 0.5f;
            var lerpY = _noise.GetWhiteNoise(0f, index) / 2f + 0.5f;
            var x = Mathf.LerpUnclamped(BorderX.x, BorderX.y, lerpX);
            var y = Mathf.LerpUnclamped(BorderY.x, BorderY.y, lerpY);
            
            Debug.Log($"({x}, {y})");
        }
    }
}