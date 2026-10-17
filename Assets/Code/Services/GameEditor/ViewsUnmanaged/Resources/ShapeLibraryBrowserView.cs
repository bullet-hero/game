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
    /// <summary> The custom-shape library browser, opened from the Shapes tab's Import button. </summary>
    public class ShapeLibraryBrowserView : LibraryBrowserView<ShapeId, CompositeShape>
    {
        public ShapeLibraryBrowserView(ShapeLibraryService library, CollectionImportService importer, GameData gameData,
            BusyGateService busy, ILocalizedText text, LocalizationService localization,
            KeybindingsService keybindings, EditorSettings editorSettings, VisualElement root)
            : base(library, importer, gameData, busy, text, localization, keybindings,
                editorSettings.Templates.ShapeLibraryItem, "shape-library-browser-list", root)
        {
        }

        protected override string RowText(CompositeShape model)
        {
            var name = string.IsNullOrEmpty(model.ShapeName) ? "(unnamed)" : model.ShapeName;
            return Text.Get("editor_shapes_row", name, model.ShapeId.value, model.TriangleCount);
        }

        protected override bool IsInLevel(CompositeShape model) => GameData.Level.Resources.CompositeShapes.ContainsKey(model.ShapeId);
        protected override ResourceRef RefOf(CompositeShape model) => ResourceRef.Of(model.ShapeId);

        // A window that stays closed for most of a session, and nothing in it lives on the
        // scheduler - the two conditions Docs/Plans/UI_PANEL_COST_PLAN_COMPLETED.md sets for this.
        protected override bool DetachWhenHidden => true;
    }
}
