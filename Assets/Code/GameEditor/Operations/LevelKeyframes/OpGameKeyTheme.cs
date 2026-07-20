using System.Collections.Generic;
using System.Linq;
using BH.Core;
using BH.Core.Models.KeyStates;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Events;
using BH.SDK.Rules;
using BH.Shared.Collections;

namespace BH.GameEditor.Operations.LevelKeyframes
{
    public class OpGameKeyTheme : LevelKeyframeOperation<ThemeKeyframe, ThemeState>
    {
        protected override List<ThemeKeyframe> GetKeyframes(Level level) => level.Game.Events.Themes;
        protected override NativeSortedList<int, ThemeState> GetGroup(ref LevelState levelState) => levelState.Themes.Keyframes;
        protected override ThemeState ToState(ThemeKeyframe keyframe, int framerate) => new(keyframe, framerate);

        // A fresh `new ThemeKeyframe()` defaults to ThemeId.Null, which isn't a registered key in
        // LevelState.Themes.Matrices - FrameMath reads Matrices[themeId] with a plain indexer (no
        // TryGetValue fallback), so a Null-id theme keyframe would throw the moment it becomes the
        // active one. Seed from an existing theme instead: nearest neighbor's ThemeId, or the
        // level's first registered theme if the track is empty. The caller (EventsTimelineView) is
        // expected to refuse adding a Theme keyframe at all when Level.Resources.Themes is empty -
        // the fallback to ThemeId.Null below only matters if that guard is ever bypassed.
        protected override ThemeKeyframe BuildNewKeyframe(Level level, int frame)
        {
            var nearest = FindNearest(GetKeyframes(level), frame);
            var themeId = nearest != null ? nearest.ThemeId : level.Resources.Themes.Keys.FirstOrDefault();
            return new ThemeKeyframe(themeId, frame, FrameRules.DefaultEase);
        }

        protected override string AddNameKey => "op_key_game_theme_add";
        protected override string RemoveNameKey => "op_key_game_theme_remove";
        protected override string MoveNameKey => "op_key_game_theme_move";
    }
}
