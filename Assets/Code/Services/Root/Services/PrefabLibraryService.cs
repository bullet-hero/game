using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Resources;
using BH.SDK.Serialization.Serializers;
using Cysharp.Threading.Tasks;

namespace BH.Services.Root.Services
{
    /// <summary>
    /// Device-wide prefab library: PersistentData/resources/prefabs/&lt;PrefabId&gt;.json|blob plus every
    /// collection's prefabs. Prefabs have no game-defined preset tier, so this is the only cross-level
    /// sharing mechanism a prefab has.
    /// </summary>
    public sealed class PrefabLibraryService : ResourceLibrary<PrefabId, Prefab>
    {
        public PrefabLibraryService(FileLoaderService fileLoader, CollectionsService collections) : base(fileLoader, collections)
        {
        }

        /// <summary> The first entry per id, the personal library winning - see <see cref="ResourceLibrary{TId,TModel}.ById"/>. </summary>
        public IReadOnlyDictionary<PrefabId, Prefab> Prefabs => ById;

        protected override DirectoryInfo Directory => PathUtils.GetPrefabsDirectoryInfo();
        protected override PrefabId IdOf(Prefab model) => model.PrefabId;
        protected override Dictionary<PrefabId, Prefab> KindOf(LevelResources resources) => resources.Prefabs;

        protected override bool TryParseId(string baseFileName, out PrefabId id)
        {
            var parsed = Guid.TryParse(baseFileName, out var guid);
            id = new PrefabId(guid);
            return parsed;
        }

        /// <summary> Writes to the personal library. Throws if a file for its id already exists. </summary>
        public UniTask SavePrefab(Prefab value, SerializationType format, CancellationToken token = default)
            => Save(value, format, token);
    }
}
