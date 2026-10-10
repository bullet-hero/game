using System.Collections.Generic;
using System.IO;
using System.Threading;
using BH.Core.Models.Levels;
using BH.SDK.Models.SettingGroups;
using BH.Shared.Logging;
using BH.Specifics.Shared.Steam;
using Cysharp.Threading.Tasks;
using Steamworks.Ugc;

namespace BH.Specifics.Steam
{
    // Keeps every item folder that is NOT a collection; an Unknown folder (still downloading, no marker yet)
    // is kept too, and the level cache reports a non-level.

    /// <summary> Levels from the Steam workshop, as Steam lists them and as they sit on disk. </summary>
    public sealed class SteamWorkshopLevelSource : IReleasableLevelSource
    {
        private readonly SteamWorkshopItems _items;
        private readonly uint _appId;

        /// <summary> The settings are held as a LIVE reference, never copied: the player may turn
        /// `ShowAllFoundContent` on while a browser is open, and the next scan must honour it. </summary>
        public SteamWorkshopLevelSource(string id, uint appId, GeneralSettings settings)
        {
            Id = id;
            _appId = appId;
            _items = new SteamWorkshopItems(appId, settings);
        }

        public string Id { get; }

        /// <summary> Always false: this folder belongs to Steam, and a level saved into it would be
        /// overwritten by the next workshop update. </summary>
        public bool IsWritable => false;

        public async UniTask CollectAsync(List<LevelSourceEntry> output, CancellationToken token)
        {
            var items = new List<SteamWorkshopItems.Item>();
            await _items.CollectAsync(items, token);

            foreach (var item in items)
            {
                if (token.IsCancellationRequested) return;
                if (WorkshopItemClassifier.Classify(item.Path) == WorkshopItemKind.Collection) continue;

                output.Add(LevelSourceEntry.OfDirectory(Id, new DirectoryInfo(item.Path), item.Confidence));
            }
        }

        // The folder is named by the published file id; any other name was dropped in by hand and has no
        // subscription to end. Without a running client nothing is released, or the folder would be
        // downloaded again.

        /// <summary> Unsubscribes from the item this folder holds. True when the folder may now be
        /// deleted: unsubscribed, never subscribed, or not an item folder at all. </summary>
        public async UniTask<bool> ReleaseAsync(DirectoryInfo directory, CancellationToken token)
        {
            if (directory == null || !ulong.TryParse(directory.Name, out var id)) return true;

            if (!SteamRuntime.EnsureInitialized(_appId))
            {
                BHLogger.LogWarning($"Steam is not running, so Workshop item {id} was not unsubscribed " +
                    "and its folder is kept: Steam would download it again.", null, nameof(SteamWorkshopLevelSource));
                return false;
            }

            var item = new Item(id);
            if (!item.IsSubscribed) return true;

            var unsubscribed = await SteamRuntime.AwaitPumped(item.Unsubscribe(), token);
            if (!unsubscribed)
                BHLogger.LogWarning($"Steam refused to unsubscribe from Workshop item {id}; its folder is kept.",
                    null, nameof(SteamWorkshopLevelSource));
            return unsubscribed;
        }
    }
}
