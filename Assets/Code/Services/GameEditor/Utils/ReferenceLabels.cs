using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;

namespace BH.Services.GameEditor.Utils
{
    // One format for every inspector row that points at a resource: the field's own name, then what
    // it currently holds. It lives here rather than at each call site because the rows sit next to
    // each other - a shape row reading "Triangle" beside a texture row reading "TextureId=2" made
    // two fields of the same kind look like two different kinds of thing. The value is the raw id
    // rather than a resolved name on purpose: a name can be missing, duplicated or renamed, while
    // the id is what the level file actually stores and what a bug report can be matched against.
    // ShapePreviewUtils.GetDisplayName is still the right call for a PICKER cell, where a readable
    // name is the whole point and the preview beside it says which shape it is.

    /// <summary> Text for an inspector button that references a resource by id. </summary>
    public static class ReferenceLabels
    {
        /// <summary> Shown in place of the id when the field holds no reference - which is an
        /// ordinary authored state for every field here, not an error. </summary>
        private const string None = "none";

        public static string Format(string field, ShapeId shapeId)
            => $"{field} ({(shapeId.IsEnabled() ? shapeId.value.ToString() : None)})";

        public static string Format(string field, TextureResourceId textureResourceId)
            => $"{field} ({(textureResourceId.IsValid() ? textureResourceId.value.ToString() : None)})";
    }
}
