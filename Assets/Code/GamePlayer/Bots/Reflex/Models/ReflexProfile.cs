namespace BH.GamePlayer.Bots.Reflex.Models
{
    // A PROFILE RATHER THAN A SECOND BOOL. ToRuntime used to take `editorPreview`, and adding
    // `menuArena` beside it would have made the two silently combinable - there is no such thing as
    // an editor preview of the menu arena, and nothing in the signature would have said so. One
    // value, one answer, and a switch that has to name every case.
    //
    // Which profile a run takes is read off LevelPlayerInfo.LaunchSource and nowhere else, so
    // nothing new is plumbed through: a launch already says which screen it belongs to.

    /// <summary> Which screen the reflex bot is resolving its tunables for. </summary>
    public enum ReflexProfile : byte
    {
        /// <summary> A run. The full ring, exactly as authored. </summary>
        Game = 0,

        /// <summary>
        /// The editor's preview player, which keeps only part of the horizon: it scrubs constantly,
        /// so most of a full ring there is rebuild that is thrown away before it is ever read.
        /// </summary>
        EditorPreview = 1,

        /// <summary>
        /// The menu's arena. Its hazards are INFRAME objects, and an inframe object holds exactly one
        /// keyframe per field - so it stands in the same place in every built future frame, and a
        /// future is not merely unnecessary here, it carries no information at all.
        /// </summary>
        MenuArena = 2,
    }
}
