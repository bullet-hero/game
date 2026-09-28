using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models.Data;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Resources;
using BH.SDK.Serialization.Serializers;
using Cysharp.Threading.Tasks;

namespace BH.Services.Root.Services
{
    /// <summary>
    /// Device-wide effect library: PersistentData/resources/effects/&lt;EffectId&gt;.json|blob plus every
    /// collection's effects.
    /// </summary>
    public sealed class EffectLibraryService : ResourceLibrary<EffectId, EffectData>
    {
        public EffectLibraryService(FileLoaderService fileLoader, CollectionsService collections) : base(fileLoader, collections)
        {
        }

        /// <summary> The first entry per id, the personal library winning - see <see cref="ResourceLibrary{TId,TModel}.ById"/>. </summary>
        public IReadOnlyDictionary<EffectId, EffectData> Effects => ById;

        protected override DirectoryInfo Directory => PathUtils.GetEffectsDirectoryInfo();
        protected override EffectId IdOf(EffectData model) => model.EffectId;
        protected override Dictionary<EffectId, EffectData> KindOf(LevelResources resources) => resources.Effects;

        protected override bool TryParseId(string baseFileName, out EffectId id)
        {
            var parsed = Guid.TryParse(baseFileName, out var guid);
            id = new EffectId(guid);
            return parsed;
        }

        /// <summary> Writes to the personal library. Throws if a file for its id already exists. </summary>
        public UniTask SaveEffect(EffectData value, SerializationType format, CancellationToken token = default)
            => Save(value, format, token);
    }
}
