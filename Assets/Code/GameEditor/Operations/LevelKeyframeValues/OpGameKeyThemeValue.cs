using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Events;
using BH.Shared.Collections;

namespace BH.GameEditor.Operations.LevelKeyframeValues
{
    public class OpGameKeyThemeValue : LevelKeyframeValueOperation<ThemeKeyframe, ThemeKeyState>
    {
        protected override List<ThemeKeyframe> GetKeyframes(Level level) => level.Game.Events.Themes;
        protected override NativeSortedList<int, ThemeKeyState> GetGroup(ref LevelState levelState) => levelState.Themes.Keyframes;
        protected override ThemeKeyState ToState(ThemeKeyframe keyframe, int framerate) => new(keyframe, framerate);
    }
}
