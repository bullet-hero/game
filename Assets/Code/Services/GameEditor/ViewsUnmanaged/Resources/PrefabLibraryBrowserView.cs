using BH.Core.Services;
using BH.SDK.Models.Data;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Utils;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.Keybindings;
using BH.Services.Shared.Progress;
using BH.Shared.Localization;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged.Resources
{
    /// <summary> The prefab library browser, opened from the Prefabs tab's Import button. </summary>
    public class PrefabLibraryBrowserView : LibraryBrowserView<PrefabId, Prefab>
    {
        public PrefabLibraryBrowserView(PrefabLibraryService library, CollectionImportService importer, GameData gameData,
            BusyGateService busy, ILocalizedText text, LocalizationService localization,
            KeybindingsService keybindings, EditorSettings editorSettings, VisualElement root)
            : base(library, importer, gameData, busy, text, localization, keybindings,
                editorSettings.Templates.PrefabLibraryItem, "prefab-library-browser-list", root)
        {
        }

        protected override string RowText(Prefab model)
        {
            var name = string.IsNullOrEmpty(model.Root?.Name) ? "(unnamed)" : model.Root.Name;
            return $"{name} ({model.PrefabId.value})";
        }

        protected override bool IsInLevel(Prefab model) => GameData.Level.Resources.Prefabs.ContainsKey(model.PrefabId);
        protected override ResourceRef RefOf(Prefab model) => ResourceRef.Of(model.PrefabId);

        // A window that stays closed for most of a session, and nothing in it lives on the
        // scheduler - the two conditions Docs/Plans/UI_PANEL_COST_PLAN_COMPLETED.md sets for this.
        protected override bool DetachWhenHidden => true;
    }
}
