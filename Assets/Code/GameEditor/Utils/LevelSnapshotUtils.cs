using System;
using BH.SDK.Models;
using BH.SDK.Utils;

namespace BH.GameEditor.Utils
{
    // The pure model half of LevelSnapshotOperation (testable without LevelStateBuilder). Both overloads
    // apply a COPY of the source: the operation holds its snapshots in the undo buffer, and shared objects
    // would let later edits mutate them (the second Undo restores what was typed since).

    /// <summary> Replaces every field of a level aggregate with a deep copy of another's. </summary>
    public static class LevelSnapshotUtils
    {
        /// <summary> Mirrors Level aggregate for aggregate - a new one on Level has to be added here
        /// too, or a rule fix landing on it would be silently dropped on commit. </summary>
        public static void Apply(Level target, Level source)
        {
            target.Settings = source.Settings.Copy();
            target.Game = source.Game.Copy();
            target.Audio = source.Audio.Copy();
            target.Resources = source.Resources.Copy();
            target.Hints = source.Hints.Copy();
        }

        /// <summary> Mirrors LevelMeta field for field - a new property on LevelMeta has to be added
        /// here too, or a rule fix landing on it would be silently dropped on commit. </summary>
        public static void Apply(LevelMeta target, LevelMeta source)
        {
            target.LevelId = source.LevelId;
            target.LevelName = source.LevelName.Copy();
            target.LevelDescription = source.LevelDescription.Copy();
            target.LevelLogo = source.LevelLogo.Copy();
            target.LevelVersion = (Version)source.LevelVersion.Clone();
            target.LevelLicense = source.LevelLicense.Copy();
            target.LevelAuthors = source.LevelAuthors.CopyList();
            target.ResourcesMeta = source.ResourcesMeta.CopyList();
            target.LevelAgeRating = source.LevelAgeRating;
            target.LevelDifficulty = source.LevelDifficulty;
        }
    }
}