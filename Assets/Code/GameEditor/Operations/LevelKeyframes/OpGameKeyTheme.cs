using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Events;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Shared.Collections;

namespace BH.GameEditor.Operations.LevelKeyframes
{
    public class OpGameKeyTheme : LevelKeyframeOperation<ThemeKeyframe, ThemeKeyState>
    {
        protected override List<ThemeKeyframe> GetKeyframes(Level level) => level.Game.Events.Themes;
        protected override NativeSortedList<int, ThemeKeyState> GetGroup(ref LevelState levelState) => levelState.Themes.Keyframes;
        protected override ThemeKeyState ToState(ThemeKeyframe keyframe, int framerate) => new(keyframe, framerate);

        // Deliberately always ThemeId.Null, not the base class's "seed from nearest neighbor"
        // default - a fresh Theme keyframe should read as explicitly unset rather than silently
        // inheriting whichever theme happens to be nearby. FrameMath.GetTheme/GetMatrix falls back
        // to ThemeMatrix.Default for Null (or any unregistered) ThemeId, and
        // InspectorEventKeyThemeView's button shows "(none)" for it - so this is never a crash risk,
        // just an explicit "pick a theme" prompt to the author.
        protected override ThemeKeyframe BuildNewKeyframe(Level level, int frame) =>
            new(ThemeId.Null, frame, FrameRules.DefaultEase);

        protected override string AddNameKey => "op_key_game_theme_add";
        protected override string RemoveNameKey => "op_key_game_theme_remove";
        protected override string MoveNameKey => "op_key_game_theme_move";
    }
}
