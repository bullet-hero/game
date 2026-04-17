using System;
using UnityEngine;

namespace Test
{
    public class TestReverseFigures : MonoBehaviour
    {
        public float Radius = 1;
        public float AngleDegrees = 0;

        private void OnDrawGizmos()
        {
            var angleRad = AngleDegrees * Mathf.Deg2Rad;
        }
    }
}