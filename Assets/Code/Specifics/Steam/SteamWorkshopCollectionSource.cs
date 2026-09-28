using System.Collections.Generic;
using System.IO;
using System.Threading;
using BH.Core.Models.Collections;
using BH.SDK.Models.SettingGroups;
using BH.Specifics.Shared.Steam;
using Cysharp.Threading.Tasks;

namespace BH.Specifics.Steam
{
    // THE COLLECTION HALF OF THE WORKSHOP: every subscribed item whose root holds a collection
    // manifest, read in place and never copied - unsubscribing makes it go away, which is what
    // unsubscribing is for. The scan is `SteamWorkshopItems`', shared with the level source.

    /// <summary> Resource collections from the Steam workshop. </summary>
    public sealed class SteamWorkshopCollectionSource : ICollectionSource
    {
        private readonly SteamWorkshopItems _items;

        /// <summary> The settings are a live reference, as for the level source. </summary>
        public SteamWorkshopCollectionSource(string id, uint appId, GeneralSettings settings)
        {
            Id = id;
            _items = new SteamWorkshopItems(appId, settings);
        }

        public string Id { get; }

        /// <summary> Always false: the folder is Steam's and the next update would overwrite an edit. </summary>
        public bool IsWritable => false;

        public async UniTask CollectAsync(List<CollectionSourceEntry> output, CancellationToken token)
        {
            var items = new List<SteamWorkshopItems.Item>();
            await _items.CollectAsync(items, token);

            foreach (var item in items)
            {
                if (token.IsCancellationRequested) return;
                if (WorkshopItemClassifier.Classify(item.Path) != WorkshopItemKind.Collection) continue;

                output.Add(new CollectionSourceEntry(Id, new DirectoryInfo(item.Path), item.Confidence));
            }
        }
    }
}
