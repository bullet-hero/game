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
using BH.Shared.Localization;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged.Resources
{
    public class LevelTexturesView : BaseLevelResourceView<TextureResourceId>
    {
        private readonly RegistryManager _registryManager;
        private readonly ILocalizedText _text;

        // The Kind dropdown's choices, rebuilt once per Refresh rather than held for the view's
        // lifetime: a row is a pooled element, so there is no per-row object to hang a
        // LocalizedEnumDropdown off, and rebuilding four strings per refresh is what makes the list
        // follow a language change for free.
        private readonly List<string> _kindChoices = new();

        private static readonly TextureKind[] KindOrder =
        {
            TextureKind.Auto, TextureKind.Photo, TextureKind.Graphic, TextureKind.PixelArt,
        };

        // Level.Resources.Textures is a Dictionary<TextureResourceId,TextureResource> (unordered,
        // not IList) - ListView needs an IList itemsSource, so this is a snapshot rebuilt in
        // GetResources() (called once per Refresh, before RefreshItems triggers per-row binds) and
        // read positionally by GetResourceIdAt/GetResourceUriAt - same approach as LevelThemesView.
        private readonly List<TextureResource> _resources = new();

        public LevelTexturesView(GameData gameData, LevelResourcesService resourcesService,
            FileSystemService fileSystem, EditorSettings editorSettings, RegistryManager registryManager,
            ResourceMetaEditorView metaEditor, LevelEditor levelEditor, OperationPool operationPool,
            ILocalizedText text, VisualElement root)
            : base(gameData, resourcesService, fileSystem, editorSettings,
                metaEditor, levelEditor, operationPool,
                "resources-textures-list", "resources-textures-uri-type", "resources-textures-uri",
                "resources-textures-browse", "resources-textures-add", root)
        {
            _registryManager = registryManager;
            _text = text;
        }

        protected override ResourceType MetaResourceType => ResourceType.Texture;

        protected override string BrowseTitle => "Select Texture";
        protected override string BrowseExtensions => "png,jpg,jpeg";

        protected override IList GetResources()
        {
            _resources.Clear();
            _resources.AddRange(GameData.Level.Resources.Textures.Values);

            _kindChoices.Clear();
            foreach (var kind in KindOrder)
                _kindChoices.Add(_text?.GetOr(EnumKeys.Key(kind), kind.ToString()) ?? kind.ToString());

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

        protected override UniTask Reimport(TextureResourceId resourceId) =>
            ResourcesService.ReimportTexture(resourceId);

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

            BindKind(element, resourceId);
        }

        // The one authored field an image carries, and the only editor surface for it. It sits on
        // the ROW rather than in an inspector because it belongs to the resource itself, exactly
        // like the reimport and metadata buttons beside it.
        //
        // The change handler is registered once per POOLED element and reads its resource from the
        // dropdown's own userData, which is the same hazard BaseLevelResourceView's own MakeItem
        // comment describes: registering it here per bind would stack one handler per rebind, and a
        // row is rebound every time the list scrolls.
        private void BindKind(VisualElement element, TextureResourceId resourceId)
        {
            var dropdown = element.Q<DropdownField>("texture-kind");
            if (dropdown == null) return;

            if (dropdown.userData == null)
                dropdown.RegisterValueChangedCallback(OnKindChanged);

            dropdown.userData = resourceId;
            dropdown.style.display = DisplayStyle.Flex;
            dropdown.choices = _kindChoices;

            var kind = GameData.Level.Resources.Textures.TryGetValue(resourceId, out var resource)
                ? resource.Kind
                : TextureKind.Auto;
            dropdown.SetValueWithoutNotify(_kindChoices[IndexOfKind(kind)]);
        }

        private void OnKindChanged(ChangeEvent<string> evt)
        {
            if (evt.target is not DropdownField dropdown) return;
            if (dropdown.userData is not TextureResourceId resourceId) return;

            var index = Mathf.Clamp(dropdown.index, 0, KindOrder.Length - 1);
            ResourcesService.SetTextureKind(resourceId, KindOrder[index]).Forget();
        }

        private static int IndexOfKind(TextureKind kind)
        {
            for (var i = 0; i < KindOrder.Length; i++)
                if (KindOrder[i] == kind)
                    return i;
            return 0;
        }
    }
}