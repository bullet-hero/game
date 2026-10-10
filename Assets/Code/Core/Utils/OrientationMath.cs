using BH.Core.Models;
using BH.Core.Models.Controls;
using BH.SDK.Models.Enums.Settings;

namespace BH.Core.Utils
{
    // Actuation (ResolveLock, mobile only) and measurement (ResolvePortrait, everywhere) are two questions:
    // Docs/Architecture/SCREEN_ORIENTATION.md. Every member takes PlatformKind as an ARGUMENT and reads no
    // Application/Screen, like InputPlatformRules - which is input only. FromLevel is a function, not a cast.

    /// <summary>
    /// Resolves which way round the game is held: the lock a device is told to take, and the
    /// portrait breakpoint every screen lays itself out against.
    /// </summary>
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public static class OrientationMath
    {
        // A ~10% dead band around the author's "about 1:1". Without it a PC window dragged across
        // square, or a tablet held at it, would flip the class every frame - and a class flip is a
        // full restyle plus a relayout of the whole panel, not a cheap write.

        /// <summary> Below this width/height ratio a landscape layout becomes portrait. </summary>
        public const float PortraitEnterAspect = 0.95f;

        /// <summary> Above this width/height ratio a portrait layout becomes landscape. </summary>
        public const float PortraitExitAspect = 1.05f;

        /// <summary> Whether this platform can be told which way to hold itself at all. A monitor
        /// cannot, so on every non-mobile platform the lock is never applied and the orientation is
        /// whatever the window's shape says it is. </summary>
        public static bool IsHonoured(PlatformKind kind) => kind == PlatformKind.Mobile;

        /// <summary> The level's preference, or the player's where the level stated none. The one
        /// place the two orientation enums meet. </summary>
        public static ScreenOrientationLock FromLevel(LevelOrientation level, ScreenOrientationLock player)
            => level switch
            {
                LevelOrientation.Horizontal => ScreenOrientationLock.Horizontal,
                LevelOrientation.Vertical => ScreenOrientationLock.Vertical,
                _ => player,
            };

        // The level wins while it runs: its author chose the frame's shape. Leaving it puts the context back
        // to Shell, so the setting returns by itself. Reached only when IsHonoured(kind), hence no platform.

        /// <summary> Which lock the device should take right now. </summary>
        public static ScreenOrientationLock ResolveLock(OrientationContext context,
            ScreenOrientationLock player, LevelOrientation level)
            => context switch
            {
                OrientationContext.Editor => ScreenOrientationLock.Horizontal,
                OrientationContext.Level => FromLevel(level, player),
                _ => player,
            };

        /// <summary> Whether the UI should lay itself out for a portrait frame, given the current
        /// width/height ratio and whether it already is. </summary>
        public static bool ResolvePortrait(float aspect, bool wasPortrait)
            => wasPortrait ? aspect < PortraitExitAspect : aspect <= PortraitEnterAspect;

        // On desktop the settings row is an INSTRUMENT: the stored value is left alone, not overwritten with
        // the measurement, so an orientation chosen on a phone survives the file being opened on a PC.

        /// <summary> What the orientation setting should display: the stored value where the
        /// platform honours it, the measured orientation where it does not. </summary>
        public static ScreenOrientationLock ResolveDisplayed(PlatformKind kind,
            ScreenOrientationLock stored, bool portrait)
        {
            if (IsHonoured(kind)) return stored;
            return portrait ? ScreenOrientationLock.Vertical : ScreenOrientationLock.Horizontal;
        }
    }
}
