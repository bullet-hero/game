using System;
using System.Collections.Generic;
using BH.SDK.Services.Shapes;
using BH.Services.Shared.Search.Models;
using UnityEngine.UIElements;
using BH.Shared.Localization;

namespace BH.Services.Shared.Search.Views
{
    // The shape picker's own filter row: one button per axis of a built-in ShapeId, cycling through
    // that axis' values. Four buttons for five fields - Slice and Variant are ONE control, because a
    // variant is only meaningful for a quarter, so a button reading "Second" beside a sector reading
    // "Full" would name a shape that does not exist.
    //
    // A CYCLING BUTTON RATHER THAN A ROW OF CHIPS PER AXIS, and that is a space decision made against
    // a real count: the four axes hold 16 forms, 6 sectors, 6 thicknesses and 2 inverts, which as
    // chips is thirty buttons above a grid that has to stay the thing being looked at. The cost is
    // that a value is reached by stepping, which is why SHIFT STEPS BACK - sixteen forms with no
    // reverse is not a control anyone works in.
    //
    // EVERY OPTION LIST COMES OUT OF THE CATALOGUE (ShapeCatalogService), never out of a literal here.
    // A ShapeId is its parameters packed one axis per nibble precisely so a new form, a new thickness
    // rung or a whole new axis costs nothing downstream - a UI that wrote the values out would be the
    // one place that promise broke.
    //
    // The sector list is the UNION over every form rather than the current form's own: the two are
    // different for forms with no sectors at all, and a list that changed length under the cursor as
    // the form stepped would make the button unpredictable. A combination that exists for no shape
    // simply finds nothing, which the empty list already says.

    /// <summary> Built-in shape parameters as a row of cycling buttons. </summary>
    public class ShapeFacetBar : VisualElement
    {
        public const string UssClassName = "search-filters";
        public const string ChipUssClassName = "search-filter";
        public const string ActiveUssClassName = "search-filter--require";
        public const string GroupUssClassName = "search-filter-group";

        // THE SHAPE VOCABULARY IS HALF TRANSLATED, and the split is the same one the shape titles
        // make: an AXIS is prose ("Form", "Thickness") and takes a key, while a VALUE is the word a
        // generated shape is already named with ("Hexagon", "Quarter 2") and stays as the catalogue
        // spells it - the button has to say the same word the rows under it do.
        private const string AnyFallback = "Any";

        private ILocalizedText _text;

        private string AnyLabel => _text == null ? AnyFallback : _text.GetOr("editor_shape-facet_any", AnyFallback);

        private string Localized(string key, string fallback)
            => _text == null ? fallback : _text.GetOr(key, fallback);

        // One axis: what it is called, the values it steps through (index 0 is always "Any"), where it
        // currently stands, and how to write that value into the filter. Keeping the write as a
        // delegate is what lets the sector axis set two fields from one step.
        private sealed class Axis
        {
            public string Name;
            public string[] Labels;
            public Action<int> Apply;
            public Button Button;
            public int Index;

            public int Count => Labels.Length;
        }

        private readonly List<Axis> _axes = new();
        private readonly VisualElement _group;

        private readonly List<ShapeForm> _forms = new();
        private readonly List<(ShapeSlice Slice, ShapeSliceVariant Variant)> _sectors = new();
        private readonly List<ShapeThickness> _thicknesses = new();

        private ShapeFacetFilter _filter;

        /// <summary>Raised whenever an axis moves, so the owner can re-run its query.</summary>
        public event Action Changed;

        /// <summary>What the picker should filter by right now.</summary>
        public ShapeFacetFilter Filter => _filter;

        public ShapeFacetBar()
        {
            AddToClassList(UssClassName);

            _group = new VisualElement { pickingMode = PickingMode.Ignore };
            _group.AddToClassList(GroupUssClassName);
            base.Add(_group);

            CollectOptions();
            BuildAxes();
            Refresh();
        }

        /// <summary> Hands the bar the text contract and relabels every axis. Called by the picker,
        /// which is what holds it - the same shape SearchFilterBar has. </summary>
        public void SetLocalization(ILocalizedText text)
        {
            _text = text;
            _axes.Clear();
            _group.Clear();
            BuildAxes();
            Refresh();
        }

        private void CollectOptions()
        {
            foreach (var form in ShapeCatalogService.EnumerateForms()) _forms.Add(form);
            foreach (var thickness in ShapeCatalogService.Thicknesses) _thicknesses.Add(thickness);

            for (var i = 0; i < _forms.Count; i++)
            {
                foreach (var sector in ShapeCatalogService.EnumerateSectors(_forms[i]))
                {
                    if (!_sectors.Contains(sector)) _sectors.Add(sector);
                }
            }
        }

        private void BuildAxes()
        {
            AddAxis(Localized("editor_shape-facet_form", "Form"), BuildLabels(_forms.Count, i => _forms[i].Name),
                index => _filter = _filter.WithForm(index == 0 ? null : _forms[index - 1]));

            AddAxis(Localized("editor_shape-facet_sector", "Sector"),
                BuildLabels(_sectors.Count, i => SectorLabel(_sectors[i])),
                index => _filter = index == 0
                    ? _filter.WithSector(null, null)
                    : _filter.WithSector(_sectors[index - 1].Slice, _sectors[index - 1].Variant));

            AddAxis(Localized("editor_shape-facet_thickness", "Thickness"),
                BuildLabels(_thicknesses.Count, i => ThicknessLabel(_thicknesses[i])),
                index => _filter = _filter.WithThickness(index == 0 ? null : _thicknesses[index - 1]));

            AddAxis(Localized("editor_shape-facet_invert", "Invert"),
                new[] { AnyLabel, Localized("editor_shape-facet_no", "No"), Localized("editor_shape-facet_yes", "Yes") },
                index => _filter = _filter.WithInvert(index == 0 ? null : index == 2));
        }

        private string[] BuildLabels(int count, Func<int, string> label)
        {
            var labels = new string[count + 1];
            labels[0] = AnyLabel;

            for (var i = 0; i < count; i++) labels[i + 1] = label(i);
            return labels;
        }

        // "Quarter 2" rather than the enum's own "Second": the variant is not a thing of its own, it is
        // the other quarter, and naming it after the sector is what makes that readable in one word.
        private static string SectorLabel((ShapeSlice Slice, ShapeSliceVariant Variant) sector)
            => sector.Variant == ShapeSliceVariant.Primary
                ? sector.Slice.ToString()
                : $"{sector.Slice} 2";

        // The enum's own names are the shorthand the shape titles already use, so the button says the
        // same word the rows do - except for Filled, which is not a rung.
        private static string ThicknessLabel(ShapeThickness thickness)
            => thickness == ShapeThickness.Filled ? "Filled" : thickness.ToString();

        private void AddAxis(string name, string[] labels, Action<int> apply)
        {
            var axis = new Axis { Name = name, Labels = labels, Apply = apply, Index = 0 };

            var button = new Button();
            button.AddToClassList("btn1");
            button.AddToClassList(ChipUssClassName);

            // Not `clicked`: that callback is handed no event, and whether Shift was down is the whole
            // difference between stepping forward and stepping back.
            button.RegisterCallback<ClickEvent>(evt => Step(axis, evt.shiftKey ? -1 : 1));

            axis.Button = button;
            _axes.Add(axis);
            _group.Add(button);
        }

        private void Step(Axis axis, int delta)
        {
            var next = axis.Index + delta;
            if (next < 0) next = axis.Count - 1;
            if (next >= axis.Count) next = 0;

            axis.Index = next;
            axis.Apply(next);

            Refresh();
            Changed?.Invoke();
        }

        /// <summary> Every axis back to Any - what opening the picker fresh must show. </summary>
        public void Reset()
        {
            _filter = default;

            for (var i = 0; i < _axes.Count; i++)
            {
                _axes[i].Index = 0;
                _axes[i].Apply(0);
            }

            Refresh();
        }

        private void Refresh()
        {
            for (var i = 0; i < _axes.Count; i++)
            {
                var axis = _axes[i];

                axis.Button.text = $"{axis.Name}: {axis.Labels[axis.Index]}";
                axis.Button.EnableInClassList(ActiveUssClassName, axis.Index != 0);
            }
        }
    }
}
