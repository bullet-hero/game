using System.Collections;
using System.Collections.Generic;
using System.Threading;
using BH.Core.Services;
using BH.GameEditor;
using BH.GameEditor.Services;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Models.Resources;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.Shared;
using Cysharp.Threading.Tasks;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged.Resources
{
    public class LevelTexturesView : BaseLevelResourceView<TextureResourceId>
    {
        private readonly RegistryManager _registryManager;

        // Level.Resources.Textures is a Dictionary<TextureResourceId,TextureResource> (unordered,
        // not IList) - ListView needs an IList itemsSource, so this is a snapshot rebuilt in
        // GetResources() (called once per Refresh, before RefreshItems triggers per-row binds) and
        // read positionally by GetResourceIdAt/GetResourceUriAt - same approach as LevelThemesView.
        private readonly List<TextureResource> _resources = new();

        public LevelTexturesView(GameData gameData, LevelResourcesService resourcesService,
            FileSystemService fileSystem, EditorSettings editorSettings, RegistryManager registryManager,
            ResourceMetaEditorView metaEditor, LevelEditor levelEditor, OperationPool operationPool,
            VisualElement root)
            : base(gameData, resourcesService, fileSystem, editorSettings,
                metaEditor, levelEditor, operationPool,
                "resources-textures-list", "resources-textures-uri-type", "resources-textures-uri",
                "resources-textures-browse", "resources-textures-add", root)
        {
            _registryManager = registryManager;
        }

        protected override ResourceType MetaResourceType => ResourceType.Texture;

        protected override string BrowseTitle => "Select Texture";
        protected override string BrowseExtensions => "png,jpg,jpeg";

        protected override IList GetResources()
        {
            _resources.Clear();
            _resources.AddRange(GameData.Level.Resources.Textures.Values);
            return _resources;
        }
        protected override TextureResourceId GetResourceIdAt(int index) => _resources[index].TextureResourceId;
        protected override string GetResourceUriAt(int index)
        {
            var sources = _resources[index].Sources;
            return sources.Count > 0 ? sources[0].Uri : string.Empty;
        }

        protected override UniTask<bool> Add(ResourceUriType uriType, string uri, CancellationToken token)
            => ResourcesService.AddTexture(uriType, uri, token);
        protected override void Remove(TextureResourceId resourceId) => ResourcesService.RemoveTexture(resourceId);
        protected override UniTask Reimport(TextureResourceId resourceId) => ResourcesService.ReimportTexture(resourceId);

        protected override void BindPreview(VisualElement element, ItemState state, TextureResourceId resourceId)
        {
            var image = element.Q<Image>("preview-texture");
            if (_registryManager.Textures.Indexes.TryGetValue(resourceId, out var entry))
            {
                image.image = entry.Texture;
                image.style.display = DisplayStyle.Flex;
            }
            else
            {
                image.image = null;
                image.style.display = DisplayStyle.None;
            }
        }
    }
}
