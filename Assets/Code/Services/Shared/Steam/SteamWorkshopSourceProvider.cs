using System;
using BH.Core.Models.Collections;
using BH.Core.Models.Levels;
using BH.SDK.Models.SettingGroups;

namespace BH.Services.Shared.Steam
{
    // HOW `Services.Root` REACHES A STEAM API IT CANNOT SEE. `Services.Steam` compiles only under
    // `BH_BUILD_STEAM`, so in eleven of the twelve builds that assembly does not exist at all - and
    // an `#if` around the call site is precisely what BUILD_CLIENT.md's "a whole integration belongs
    // in its own assembly with defineConstraints" rule exists to keep out of the screens.
    //
    // So the dependency is INVERTED, the same way `BuildSpecResolver.EditorResolver` inverts the one
    // between this assembly and `Services.Editor`: this side owns a delegate whose default answer is
    // "there is no workshop source", and the side that can actually answer installs itself into it
    // on startup. A build with no Steam assembly simply never sets it, and every caller takes the
    // null branch it already had to write for an unauthored app id.
    //
    // IT HANDS BACK A SOURCE, NOT A FOLDER, and that is the shape the workshop actually has. Steam
    // does not promise that subscribed items sit under one directory - it answers per item, and it
    // answers asynchronously - so a `string` here would have forced the caller to invent a root that
    // Steam never named. `ILevelSource` already covers this exactly: its own header says a source
    // yields ENTRIES rather than being a directory, and that an implementation which has to reach
    // the network fits with no change.
    //
    // EVERY INPUT TRAVELS AS AN ARGUMENT, because this assembly must decide none of them: the id is
    // the level source asset's (it is also the browser's filter chip and its localization key
    // suffix), which app a build is, is `BuildSpec.SteamAppId`, and the settings are the player's.
    // The settings go through as a LIVE reference rather than a copied value - the source reads
    // `ShowAllFoundContent` on every scan, so toggling it while a browser is open takes effect.

    /// <summary> The Steam workshop as a level source, in the builds that can answer at all. </summary>
    public static class SteamWorkshopSourceProvider
    {
        /// <summary> Installed by `Services.Steam` on startup. Null in every build shipping no Steam
        /// integration, which is the ordinary case rather than a fault. </summary>
        public static Func<string, uint, GeneralSettings, ILevelSource> Provider;

        /// <summary> The workshop source for the given app, or null when this build ships no Steam
        /// integration at all. A source that comes back still contributes nothing when Steam is not
        /// running - that is its own business, not a reason to have no source. </summary>
        public static ILevelSource Create(string id, uint appId, GeneralSettings settings)
            => Provider?.Invoke(id, appId, settings);

        // THE SAME WORKSHOP, ASKED FOR COLLECTIONS. One Workshop item kind carries both levels and
        // collections, told apart by the file at the item's root; the level source keeps everything
        // that is not a collection and this one keeps only collections, so each browser sees its own.

        /// <summary> Installed by `Specifics.Steam` alongside <see cref="Provider"/>. </summary>
        public static Func<string, uint, GeneralSettings, ICollectionSource> CollectionProvider;

        /// <summary> The workshop as a collection source, or null when this build ships no Steam
        /// integration. </summary>
        public static ICollectionSource CreateCollections(string id, uint appId, GeneralSettings settings)
            => CollectionProvider?.Invoke(id, appId, settings);

        // WHY THE CLIENT COMES UP AT BOOT RATHER THAN ON THE FIRST QUESTION, which is what it used
        // to do. Steam decides what a session IS in the first second: its own log runs
        // LaunchApp -> CreatingProcess -> Game process added -> WaitingGameWindow -> Completed and
        // is done before the menu is drawn. A game that identifies itself to the client minutes
        // later - when a level browser first scans - or never at all, which is the ordinary session
        // here, is a process Steam launched and never heard from. Every other title on the machine
        // calls SteamAPI_Init within a second of starting, and Steamworks' own documentation asks
        // for it "as early as possible"; we were the outlier, and the symptom was a client that
        // never took the game out of "Stopping" after it exited.
        //
        // IT IS STILL NOT EARLIER THAN THE APP ID EXISTS. SteamWorkshopInstaller runs at
        // BeforeSceneLoad and cannot do this: the id is BuildSpec.SteamAppId, and the spec arrives
        // with the scene. RootScope resolving that spec is the first moment the question can be
        // answered at all, which is where this is called from.
        //
        // A SECOND CALL COSTS NOTHING: SteamRuntime tries exactly once per session and every later
        // caller - the workshop scan among them - takes its early exit.

        /// <summary> Installed by `Specifics.Steam` alongside <see cref="Provider"/>. Null in every
        /// build shipping no Steam integration. </summary>
        public static Action<uint> Initializer;

        /// <summary> Brings the Steam client up for this app, in the builds that have one. Does
        /// nothing anywhere else, and never throws. </summary>
        public static void EnsureInitialized(uint appId) => Initializer?.Invoke(appId);
    }
}
