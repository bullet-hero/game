using System;
using BH.SDK.Models;
using BH.SDK.Utils;

namespace BH.GameEditor.Utils
{
    // Whole-aggregate replacement, used by OpLevelFixRules to swap a level (and its metadata) for a
    // repaired snapshot in one undoable step. It lives here, apart from the operation, because the
    // operation itself needs LevelStateBuilder and so cannot be exercised without a loaded project -
    // this half is pure model work and is covered by LevelSnapshotUtilsTests.
    //
    // Both overloads apply a COPY of the source, never the source object graph itself. An operation
    // holds its before/after snapshots for as long as it sits in the undo buffer, so handing the live
    // model the snapshot's own objects would let every later edit mutate the snapshot in place: the
    // first Undo would look right, the second would restore whatever the author has since typed.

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
            target.LevelContentDescriptors = source.LevelContentDescriptors;
        }
    }
}