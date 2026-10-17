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
    /// <summary> The effect library browser, opened from the Effects tab's Import button. </summary>
    public class EffectLibraryBrowserView : LibraryBrowserView<EffectId, EffectData>
    {
        public EffectLibraryBrowserView(EffectLibraryService library, CollectionImportService importer, GameData gameData,
            BusyGateService busy, ILocalizedText text, LocalizationService localization,
            KeybindingsService keybindings, EditorSettings editorSettings, VisualElement root)
            : base(library, importer, gameData, busy, text, localization, keybindings,
                editorSettings.Templates.EffectLibraryItem, "effect-library-browser-list", root)
        {
        }

        protected override string RowText(EffectData model)
        {
            var name = string.IsNullOrEmpty(model.Name) ? "(unnamed)" : model.Name;
            return $"{name} ({model.EffectId.value})";
        }

        protected override bool IsInLevel(EffectData model) => GameData.Level.Resources.Effects.ContainsKey(model.EffectId);
        protected override ResourceRef RefOf(EffectData model) => ResourceRef.Of(model.EffectId);

        // A window that stays closed for most of a session, and nothing in it lives on the
        // scheduler - the two conditions Docs/Plans/UI_PANEL_COST_PLAN_COMPLETED.md sets for this.
        protected override bool DetachWhenHidden => true;
    }
}
