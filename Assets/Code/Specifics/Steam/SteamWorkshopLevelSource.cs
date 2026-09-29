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
    // THE LEVEL HALF OF THE WORKSHOP. The scan itself - query, disk, merge, confidence - is
    // `SteamWorkshopItems`'; this keeps every item folder that is NOT a collection. An Unknown folder
    // is kept too, exactly as before collections existed: an item still downloading has no marker yet,
    // and the level cache is what reports a folder that turns out not to be a level.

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

        // THE FOLDER IS NAMED BY THE ITEM'S PUBLISHED FILE ID, which is how SteamWorkshopItems finds
        // it in the first place. A folder named otherwise was dropped in by hand and has no
        // subscription to end. Without a running client nothing is released: the folder would be
        // deleted and downloaded again on the next start, which reads as a delete that did nothing.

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
