using BH.SDK.Services.Shapes;

namespace BH.Services.Shared.Search.Models
{
    // The shape picker's own filter, by what a thing IS: a built-in ShapeId is its parameters, one axis per
    // nibble. Every axis is NULLABLE, null = any. Slice and Variant are ONE control (ShapeFacetBar).
    // Accepts takes decoded parameters; the decode lives in ShapeSearchProvider.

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
