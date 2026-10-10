using System;
using BH.Core.Models.Collections;
using BH.Core.Models.Levels;
using BH.SDK.Models.SettingGroups;

namespace BH.Services.Shared.Steam
{
    // Inverted: `Specifics.Steam` compiles only under BH_BUILD_STEAM, so this side owns a delegate (default
    // "no workshop source") that it installs itself into. Hands back a SOURCE, not a folder. Every input is
    // an ARGUMENT. Why: BUILD_SPECIFICATIONS.md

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

        // The client comes up at BOOT, called once RootScope has resolved the spec (the app id arrives with
        // the scene; BeforeSceneLoad is too early). A second call is free: SteamRuntime tries once per
        // session. Why: BUILD_SPECIFICATIONS.md

        /// <summary> Installed by `Specifics.Steam` alongside <see cref="Provider"/>. Null in every
        /// build shipping no Steam integration. </summary>
        public static Action<uint> Initializer;

        /// <summary> Brings the Steam client up for this app, in the builds that have one. Does
        /// nothing anywhere else, and never throws. </summary>
        public static void EnsureInitialized(uint appId) => Initializer?.Invoke(appId);
    }
}
