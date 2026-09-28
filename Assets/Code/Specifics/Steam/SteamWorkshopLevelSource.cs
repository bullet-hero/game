using System.Collections.Generic;
using System.IO;
using System.Threading;
using BH.Core.Models.Levels;
using BH.SDK.Models.SettingGroups;
using BH.Specifics.Shared.Steam;
using Cysharp.Threading.Tasks;

namespace BH.Specifics.Steam
{
    // THE LEVEL HALF OF THE WORKSHOP. The scan itself - query, disk, merge, confidence - is
    // `SteamWorkshopItems`'; this keeps every item folder that is NOT a collection. An Unknown folder
    // is kept too, exactly as before collections existed: an item still downloading has no marker yet,
    // and the level cache is what reports a folder that turns out not to be a level.

    /// <summary> Levels from the Steam workshop, as Steam lists them and as they sit on disk. </summary>
    public sealed class SteamWorkshopLevelSource : ILevelSource
    {
        private readonly SteamWorkshopItems _items;

        /// <summary> The settings are held as a LIVE reference, never copied: the player may turn
        /// `ShowAllFoundContent` on while a browser is open, and the next scan must honour it. </summary>
        public SteamWorkshopLevelSource(string id, uint appId, GeneralSettings settings)
        {
            Id = id;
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
    }
}
