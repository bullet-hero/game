using System;
using Core.Models.Keyframes;
using Unity.Collections;

namespace Core.Models.Data
{
    public struct ThemeData : IDisposable
    {
        public NativeList<ThemeMatrix> Matrices;
        public NativeList<ThemeInstance> Keyframes;

        public void Dispose()
        {
            Matrices.Dispose();
            Keyframes.Dispose();
        }
    }
}