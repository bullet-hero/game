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
    /// Device-wide custom-shape library: PersistentData/resources/shapes/&lt;ShapeId&gt;.json|blob plus
    /// every collection's shapes.
    /// </summary>
    public sealed class ShapeLibraryService : ResourceLibrary<ShapeId, CompositeShape>
    {
        public ShapeLibraryService(FileLoaderService fileLoader, CollectionsService collections) : base(fileLoader, collections)
        {
        }

        /// <summary> The first entry per id, the personal library winning - see <see cref="ResourceLibrary{TId,TModel}.ById"/>. </summary>
        public IReadOnlyDictionary<ShapeId, CompositeShape> Shapes => ById;

        protected override DirectoryInfo Directory => PathUtils.GetShapesDirectoryInfo();
        protected override ShapeId IdOf(CompositeShape model) => model.ShapeId;
        protected override Dictionary<ShapeId, CompositeShape> KindOf(LevelResources resources) => resources.CompositeShapes;

        protected override bool TryParseId(string baseFileName, out ShapeId id)
        {
            var parsed = Guid.TryParse(baseFileName, out var guid);
            id = new ShapeId(guid);
            return parsed;
        }

        /// <summary> Writes to the personal library. Throws if a file for its id already exists. </summary>
        public UniTask SaveShape(CompositeShape value, SerializationType format, CancellationToken token = default)
            => Save(value, format, token);
    }
}
