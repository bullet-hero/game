using BH.SDK.Services.Shapes;

namespace BH.Services.GameEditor.Models.Search
{
    // The shape picker's own filter, and the one place in this system that filters by what a thing IS
    // rather than by where it came from or what state it is in. It can exist at all because a built-in
    // ShapeId IS its parameters packed one axis per nibble (ShapeCatalogService) - the classification
    // is already in the format, so this reads it instead of inventing a parallel one. That is also why
    // a new form, a new thickness rung or a whole new axis costs the UI nothing: the option lists are
    // enumerated from the catalogue, never written out.
    //
    // Every axis is NULLABLE and null means "any", which is not the same as a mask with every bit set:
    // an author narrows one axis at a time, and a mask would have to be re-widened to every legal value
    // of an axis whose legal values differ per form (EnumerateSectors is per-form).
    //
    // Slice and Variant are two fields but ONE control - see ShapeFacetBar. A variant is only
    // meaningful for a quarter (ShapeParameters' own header), so a control offering "Second" while the
    // sector reads "Full" would describe a shape that does not exist.
    //
    // Nothing here decodes an id. Accepts takes already-decoded parameters, so this struct stays pure
    // and testable against the whole catalogue without a level, a registry or a panel; the decode
    // lives in ShapeSearchProvider, which is the only thing holding an entry's payload.

    /// <summary> Which built-in shape parameters a picker currently accepts. </summary>
    public readonly struct ShapeFacetFilter
    {
        public readonly ShapeForm? Form;
        public readonly ShapeSlice? Slice;
        public readonly ShapeSliceVariant? Variant;
        public readonly ShapeThickness? Thickness;

        /// <summary> Null accepts both; false accepts only plain shapes, true only inverted ones. </summary>
        public readonly bool? Invert;

        public ShapeFacetFilter(ShapeForm? form = null, ShapeSlice? slice = null,
            ShapeSliceVariant? variant = null, ShapeThickness? thickness = null, bool? invert = null)
        {
            Form = form;
            Slice = slice;
            Variant = variant;
            Thickness = thickness;
            Invert = invert;
        }

        /// <summary> Whether every axis is unset - the filter accepts the whole catalogue. </summary>
        public bool IsAny => !Form.HasValue && !Slice.HasValue && !Variant.HasValue
                             && !Thickness.HasValue && !Invert.HasValue;

        public ShapeFacetFilter WithForm(ShapeForm? form)
            => new(form, Slice, Variant, Thickness, Invert);

        /// <summary> Both halves of the sector axis at once - they are one control. </summary>
        public ShapeFacetFilter WithSector(ShapeSlice? slice, ShapeSliceVariant? variant)
            => new(Form, slice, variant, Thickness, Invert);

        public ShapeFacetFilter WithThickness(ShapeThickness? thickness)
            => new(Form, Slice, Variant, thickness, Invert);

        public ShapeFacetFilter WithInvert(bool? invert)
            => new(Form, Slice, Variant, Thickness, invert);

        /// <summary> Whether a shape with these parameters survives every set axis. </summary>
        public bool Accepts(in ShapeParameters parameters)
        {
            if (Form.HasValue && parameters.Form != Form.Value) return false;
            if (Slice.HasValue && parameters.Slice != Slice.Value) return false;
            if (Variant.HasValue && parameters.Variant != Variant.Value) return false;
            if (Thickness.HasValue && parameters.Thickness != Thickness.Value) return false;
            if (Invert.HasValue && parameters.Invert != Invert.Value) return false;

            return true;
        }
    }
}
