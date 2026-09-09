using BH.Core.Models;
using BH.Core.Models.Controls;
using BH.SDK.Models.Enums.Settings;

namespace BH.Core.Utils
{
    // ACTUATION AND MEASUREMENT ARE TWO DIFFERENT QUESTIONS, and keeping them apart is what lets one
    // system serve a phone and a desktop at once. On a phone the game TELLS the device which way to
    // be held; on a desktop nothing rotates, so the game MEASURES the window it was given and lays
    // itself out for that. A monitor therefore behaves like a phone whose orientation is changed
    // from the outside - the player drags the window or turns the panel, and the game only reports
    // it. ResolveLock answers the first question and is reached on mobile alone; ResolvePortrait
    // answers the second and is asked everywhere.
    //
    // Every member takes PlatformKind as an ARGUMENT and reads no Application/Screen/SystemInfo,
    // which is the same contract InputPlatformRules keeps and for the same reason: a wrong answer
    // here is invisible until someone launches the game on that platform, so the tables have to be
    // testable with no device attached. This does NOT live beside that file, because its header's
    // claim - "the only place a per-platform INPUT decision is written down" - is true, and
    // orientation is not input. Core/Utils is where the same contract already lives a second time,
    // in AntiAliasingModeUtils.
    //
    // The one conversion between ScreenOrientationLock and LevelOrientation is FromLevel, and it is
    // deliberately a function rather than a cast even though the values line up - the same
    // discipline InputPlatformRules.SetMode keeps between ControlMode and the per-device modes.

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

        // THE LEVEL WINS WHILE IT RUNS. A level is a composition inside a frame and its author chose
        // that frame's shape, so for as long as it is playing the author outranks the player - and
        // "the setting comes back afterwards" needs no rule of its own, because leaving the level
        // puts the context back to Shell. Reached only when IsHonoured(kind); a desktop never gets
        // here, which is why the platform is not an argument.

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

        // On a desktop the settings row is an INSTRUMENT, not a control: it reports the shape of the
        // window the player made, and changes as they resize it. The stored value is deliberately
        // left alone rather than overwritten with the measurement, so an orientation chosen on a
        // phone survives the same settings file being opened on a PC.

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
