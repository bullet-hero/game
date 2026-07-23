using System;
using System.Collections.Generic;
using BH.Core.Models.KeyStates;
using BH.Core.Models.Scriptables;
using BH.SDK.Models.Events;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.Shared.Collections;
using Unity.Collections;

namespace BH.Core.Models.Groups
{
    public struct ThemesGroup : IDisposable
    {
        public NativeHashMap<ThemeId, ThemeMatrix> Matrices;
        public NativeSortedList<int, ThemeState> Keyframes;

        public void AddGameDefined(IReadOnlyList<ThemeMatrixPresetScriptable> themes)
        {
            foreach (var theme in themes)
                Matrices.Add(theme.ThemeId, new ThemeMatrix(theme.Matrix));
        }
        public void AddUserDefined(Dictionary<ThemeId, Theme> themes, List<ThemeKeyframe> themeKeyframes, int framerate)
        {
            foreach (var (themeId, theme) in themes)
                Matrices.Add(themeId, new ThemeMatrix(theme));
            foreach (var themeKeyframe in themeKeyframes)
                Keyframes.Add(themeKeyframe.Frame, new ThemeState(themeKeyframe, framerate));
        }
        public void RemoveUserDefined(Dictionary<ThemeId, Theme> themes)
        {
            foreach (var themeId in themes.Keys)
                Matrices.Remove(themeId);
            Keyframes.Clear();
        }
        public void Clear()
        {
            Matrices.Clear();
            Keyframes.Clear();
        }
        
        public ThemesGroup(int themesCapacity, int themeKeysCapacity)
        {
            Matrices = new NativeHashMap<ThemeId, ThemeMatrix>(themesCapacity, Allocator.Persistent);
            Keyframes = new NativeSortedList<int, ThemeState>(themeKeysCapacity, Allocator.Persistent);
        }
        public void Dispose()
        {
            Matrices.Dispose();
            Keyframes.Dispose();
        }
    }
}