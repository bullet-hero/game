using System;
using System.Collections.Generic;
using BH.Core.Models.KeyStates;
using BH.SDK.Models.Events;
using BH.SDK.Models.Values;
using Unity.Collections;

namespace BH.Core.Models.Groups
{
    public struct ThemesGroup : IDisposable
    {
        public NativeList<ThemeMatrix> Matrices;
        public NativeList<ThemeState> Keyframes;

        public void Add(List<Theme> themes, List<ThemeKeyframe> themeKeyframes, int framerate)
        {
            foreach (var theme in themes)
                Matrices.Add(new ThemeMatrix(theme));
            foreach (var themeKeyframe in themeKeyframes)
                Keyframes.Add(new ThemeState(themeKeyframe, framerate));
        }
        public void Clear()
        {
            Matrices.Clear();
            Keyframes.Clear();
        }
        
        public ThemesGroup(int themesCapacity, int themeKeysCapacity)
        {
            Matrices = new NativeList<ThemeMatrix>(themesCapacity, Allocator.Persistent);
            Keyframes = new NativeList<ThemeState>(themeKeysCapacity, Allocator.Persistent);
        }
        public void Dispose()
        {
            Matrices.Dispose();
            Keyframes.Dispose();
        }
    }
}