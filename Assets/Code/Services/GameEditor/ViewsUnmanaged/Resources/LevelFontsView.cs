using BH.Services.Shared.Storage;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using BH.GameEditor;
using BH.GameEditor.Services;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Models.Resources;
using BH.SDK.Utils;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.Shared;
using BH.Services.Shared.Progress;
using BH.Shared.Localization;
using Cysharp.Threading.Tasks;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged.Resources
{
    public class LevelFontsView : BaseLevelResourceView<FontResourceId>
    {
        // See LevelTexturesView's _resources field comment - same reason (Dictionary itemsSource
        // snapshot for ListView).
        private readonly List<FontResource> _resources = new();

        public LevelFontsView(GameData gameData, LevelResourcesService resourcesService,
            FileSystemService fileSystem, EditorSettings editorSettings,
            ResourceMetaEditorView metaEditor, LevelEditor levelEditor, OperationPool operationPool,
            BusyGateService busy, ResourceDeleteConfirmView deleteConfirm, ILocalizedText text,
            VisualElement root)
            : base(gameData, resourcesService, fileSystem, editorSettings,
                metaEditor, levelEditor, operationPool, busy, deleteConfirm, text,
                "resources-fonts-list", "resources-fonts-uri-type", "resources-fonts-uri",
                "resources-fonts-browse", "resources-fonts-add", root)
        {
        }

        protected override ResourceType MetaResourceType => ResourceType.Font;

        protected override string BrowseTitle => Text.Get("editor_resources_browse_font");
        protected override string BrowseExtensions => "ttf,otf";

        protected override IList GetResources()
        {
            _resources.Clear();
            _resources.AddRange(GameData.Level.Resources.Fonts.Values);
            return _resources;
        }
        protected override FontResourceId GetResourceIdAt(int index) => _resources[index].FontResourceId;
        protected override string GetResourceUriAt(int index)
        {
            var sources = _resources[index].Sources;
            return sources.Count > 0 ? sources[0].Uri : string.Empty;
        }

        protected override UniTask<bool> Add(ResourceUriType uriType, string uri, CancellationToken token)
            => ResourcesService.AddFont(uriType, uri, token);

        // The level walked whole, templates included - see the SDK's ResourceReferenceUtils.
        protected override int CountReferences(FontResourceId resourceId)
            => ResourceReferenceUtils.CountFontReferences(GameData.Level, resourceId);

        protected override void Remove(FontResourceId resourceId)
            => ResourcesService.RemoveFont(resourceId);
        protected override UniTask Reimport(FontResourceId resourceId)
            => ResourcesService.ReimportFont(resourceId);

        // A tab: ButtonMaskGroupWrapper hides it whenever another one is picked, so it leaves the
        // panel while unselected, and anything it schedules waits for the next show.
        // Docs/Plans/UI_PANEL_COST_PLAN_COMPLETED.md sets the conditions.
        protected override bool DetachWhenHidden => true;
    }
}
