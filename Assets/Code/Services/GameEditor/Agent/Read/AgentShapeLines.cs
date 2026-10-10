using System;
using System.Collections.Generic;
using System.Linq;
using BH.SDK.Agent.Messages;
using BH.SDK.Models;
using BH.SDK.Services.Shapes;
using BH.Services.Shared.Search.Models;

namespace BH.Services.GameEditor.Agent.Read
{
    /// <summary> <c>shapes.find</c>: the built-in catalog by form, sector, thickness or name fragment, plus the
    /// shapes the level defines itself. </summary>
    public static class AgentShapeLines
    {
        private const string Ring = "ring";

        /// <summary> One line per shape: <c>&lt;guid&gt; Circle_S2_T8 (Circle, half, ring 1/8)</c>. Null with
        /// <paramref name="error"/> set when a filter value is not one the catalog has. </summary>
        public static List<string> Find(Level level, ShapesFindRequest request, out string error)
        {
            error = null;

            ShapeForm? form = null;
            if (!string.IsNullOrEmpty(request.Form))
            {
                form = ParseForm(request.Form);
                if (!form.HasValue)
                {
                    error = $"\"{request.Form}\" is not a form; use one of " +
                            $"{string.Join(", ", ShapeCatalogService.EnumerateForms().Select(f => f.Name))}.";
                    return null;
                }
            }

            ShapeSlice? slice = null;
            ShapeSliceVariant? variant = null;
            if (!string.IsNullOrEmpty(request.Sector) && !TryParseSector(request.Sector, out slice, out variant))
            {
                error = $"\"{request.Sector}\" is not a sector; use full, half, quarter, quarter2 or eighth.";
                return null;
            }

            ShapeThickness? thickness = null;
            var anyRing = false;
            if (!string.IsNullOrEmpty(request.Thickness))
            {
                anyRing = string.Equals(request.Thickness, Ring, StringComparison.OrdinalIgnoreCase);
                if (!anyRing)
                {
                    if (!Enum.TryParse(request.Thickness, true, out ShapeThickness parsed))
                    {
                        error = $"\"{request.Thickness}\" is not a thickness; use filled, ring, T2, T4, T8, T16 or T32.";
                        return null;
                    }

                    thickness = parsed;
                }
            }

            var facets = new ShapeFacetFilter(form, slice, variant, thickness);
            var lines = new List<string>();

            foreach (var parameters in ShapeCatalogService.EnumerateCatalog())
            {
                if (!facets.Accepts(parameters)) continue;
                if (anyRing && !parameters.IsRing) continue;

                var name = ShapeCatalogService.GetName(parameters);
                var display = ShapeCatalogService.GetDisplayName(parameters);
                if (!NameMatches(request.Name, name, display)) continue;

                lines.Add($"{ShapeCatalogService.ToShapeId(parameters).value} {name} ({display})");
            }

            // The level's own shapes carry no form, sector or thickness, so only a name can find them.
            if (form == null && slice == null && thickness == null && !anyRing)
            {
                foreach (var shape in level.Resources.CompositeShapes.Values.OrderBy(s => s.ShapeId.value))
                {
                    if (!NameMatches(request.Name, shape.ShapeName, null)) continue;
                    lines.Add($"{shape.ShapeId.value} \"{shape.ShapeName}\" (level)");
                }
            }

            return lines;
        }

        private static bool NameMatches(string fragment, string name, string display)
        {
            if (string.IsNullOrEmpty(fragment)) return true;

            return (name != null && name.IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0)
                   || (display != null && display.IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static ShapeForm? ParseForm(string text)
        {
            foreach (var form in ShapeCatalogService.EnumerateForms())
                if (string.Equals(form.Name, text, StringComparison.OrdinalIgnoreCase)) return form;

            return null;
        }

        private static bool TryParseSector(string text, out ShapeSlice? slice, out ShapeSliceVariant? variant)
        {
            slice = null;
            variant = null;

            var second = text.EndsWith("2", StringComparison.Ordinal);
            var name = second ? text.Substring(0, text.Length - 1).TrimEnd('_') : text;
            if (!Enum.TryParse(name, true, out ShapeSlice parsed)) return false;

            slice = parsed;
            if (second) variant = ShapeSliceVariant.Second;
            return !second || parsed == ShapeSlice.Quarter;
        }
    }
}
