using System;
using UnityEngine;

namespace Test
{
    public class TestInitializer : MonoBehaviour
    {
        private void Start()
        {
            // Target - 60 fps minimum everywhere, on PC - unlimited 
            Application.targetFrameRate = 60;
        }
    }
}