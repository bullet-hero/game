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
    /// Device-wide theme library: PersistentData/resources/themes/&lt;ThemeId&gt;.json|blob plus every
    /// collection's themes.
    /// </summary>
    public sealed class ThemeLibraryService : ResourceLibrary<ThemeId, ThemeData>
    {
        public ThemeLibraryService(FileLoaderService fileLoader, CollectionsService collections) : base(fileLoader, collections)
        {
        }

        /// <summary> The first entry per id, the personal library winning - see <see cref="ResourceLibrary{TId,TModel}.ById"/>. </summary>
        public IReadOnlyDictionary<ThemeId, ThemeData> Themes => ById;

        protected override DirectoryInfo Directory => PathUtils.GetThemesDirectoryInfo();
        protected override ThemeId IdOf(ThemeData model) => model.ThemeId;
        protected override Dictionary<ThemeId, ThemeData> KindOf(LevelResources resources) => resources.Themes;

        protected override bool TryParseId(string baseFileName, out ThemeId id)
        {
            var parsed = Guid.TryParse(baseFileName, out var guid);
            id = new ThemeId(guid);
            return parsed;
        }

        /// <summary> Writes to the personal library. Throws if a file for its id already exists. </summary>
        public UniTask SaveTheme(ThemeData value, SerializationType format, CancellationToken token = default)
            => Save(value, format, token);
    }
}
