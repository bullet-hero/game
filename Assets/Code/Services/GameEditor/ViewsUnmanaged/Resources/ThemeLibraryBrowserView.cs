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
    /// <summary> The theme library browser, opened from the Themes tab's Import button. </summary>
    public class ThemeLibraryBrowserView : LibraryBrowserView<ThemeId, ThemeData>
    {
        public ThemeLibraryBrowserView(ThemeLibraryService library, CollectionImportService importer, GameData gameData,
            BusyGateService busy, ILocalizedText text, LocalizationService localization,
            KeybindingsService keybindings, EditorSettings editorSettings, VisualElement root)
            : base(library, importer, gameData, busy, text, localization, keybindings,
                editorSettings.Templates.ThemeLibraryItem, "theme-library-browser-list", root)
        {
        }

        protected override string RowText(ThemeData model)
        {
            var name = string.IsNullOrEmpty(model.Name) ? "(unnamed)" : model.Name;
            return $"{name} ({model.ThemeId.value})";
        }

        protected override bool IsInLevel(ThemeData model) => GameData.Level.Resources.Themes.ContainsKey(model.ThemeId);
        protected override ResourceRef RefOf(ThemeData model) => ResourceRef.Of(model.ThemeId);

        // A window that stays closed for most of a session, and nothing in it lives on the
        // scheduler - the two conditions Docs/Plans/UI_PANEL_COST_PLAN_COMPLETED.md sets for this.
        protected override bool DetachWhenHidden => true;
    }
}
