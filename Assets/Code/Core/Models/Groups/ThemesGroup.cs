using System;
using BH.Core.Models.Keyframes;
using Unity.Collections;

namespace BH.Core.Models.Groups
{
    public struct ThemesGroup : IDisposable
    {
        public NativeList<ThemeMatrix> Matrices;
        public NativeList<ThemeState> Keyframes;

        public void Dispose()
        {
            Matrices.Dispose();
            Keyframes.Dispose();
        }
    }
}