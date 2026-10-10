namespace BH.GamePlayer.Bots.Reflex.Models
{
    // A profile, not a second bool: an editor preview of the menu arena does not exist, and two bools
    // would silently combine into it. Read off LevelPlayerInfo.LaunchSource and nowhere else.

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
        /// The menu's arena. Its hazards are INFRAME objects (one keyframe per field), so every built
        /// future frame is identical and a future carries no information.
        /// </summary>
        MenuArena = 2,
    }
}
