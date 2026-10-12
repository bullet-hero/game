using System;
using System.Collections.Generic;
using System.Linq;
using BH.SDK.Agent.Messages;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Services.Shapes;
using BH.Services.Shared.Search.Models;

namespace BH.Services.GameEditor.Agent.Read
{
    /// <summary> One shape a filter found: the built-in catalog's, or one the level defines itself. </summary>
    public readonly struct AgentShapeEntry
    {
        public readonly ShapeId Id;
        public readonly string Name;
        public readonly string Display;
        public readonly bool OwnedByLevel;

        public AgentShapeEntry(ShapeId id, string name, string display, bool ownedByLevel)
        {
            Id = id;
            Name = name;
            Display = display;
            OwnedByLevel = ownedByLevel;
        }
    }

    /// <summary> <c>shapes.find</c>: the built-in catalog by form, sector, thickness or name fragment, plus the
    /// shapes the level defines itself. </summary>
    public static class AgentShapeLines
    {
        private const string Ring = "ring";

        /// <summary> One line per shape: <c>&lt;guid&gt; Circle_S2_T8 (Circle, half, ring 1/8)</c>. Null with
        /// <paramref name="error"/> set when a filter value is not one the catalog has. </summary>
        public static List<string> Find(Level level, ShapesFindRequest request, out string error)
        {
            var entries = Entries(level, request.Form, request.Sector, request.Thickness, request.Name, out error);
            return entries?.Select(e => Line(e) + Drawn(level, e)).ToList();
        }

        /// <summary> <see cref="Find"/>'s line for one shape. </summary>
        public static string Line(AgentShapeEntry entry) => entry.OwnedByLevel
            ? $"{entry.Id.value} \"{entry.Name}\" (level)"
            : $"{entry.Id.value} {entry.Name} ({entry.Display})";

        // What the shape fills of its rect when it does not fill it all: a triangle at size (2, 2) draws 2 x 1.73.
        private static string Drawn(Level level, AgentShapeEntry entry)
        {
            List<BH.SDK.Models.Values.Vector2Value> vertices = null;
            if (entry.OwnedByLevel && level.Resources.CompositeShapes.TryGetValue(entry.Id, out var own))
                vertices = own.Vertices;
            else if (ShapeCatalogService.TryDecode(entry.Id, out var parameters))
                vertices = ShapeCatalogService.Build(parameters)?.Vertices;
            if (vertices == null || vertices.Count == 0) return string.Empty;

            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            foreach (var v in vertices)
            {
                if (v == null) continue;
                minX = Math.Min(minX, v.X);
                maxX = Math.Max(maxX, v.X);
                minY = Math.Min(minY, v.Y);
                maxY = Math.Max(maxY, v.Y);
            }

            var width = maxX - minX;
            var height = maxY - minY;
            if (width > 0.995f && height > 0.995f) return string.Empty;
            return FormattableString.Invariant($" draws {width:0.###}x{height:0.###} of its rect");
        }

        /// <summary> The shapes matching the filters: the catalog's in its order, then the level's own by id.
        /// Null with <paramref name="error"/> set when a filter value is not one the catalog has. </summary>
        public static List<AgentShapeEntry> Entries(Level level, string formText, string sectorText,
            string thicknessText, string nameFragment, out string error)
        {
            error = null;

            ShapeForm? form = null;
            if (!string.IsNullOrEmpty(formText))
            {
                form = ParseForm(formText);
                if (!form.HasValue)
                {
                    error = $"\"{formText}\" is not a form; use one of " +
                            $"{string.Join(", ", ShapeCatalogService.EnumerateForms().Select(f => f.Name))}.";
                    return null;
                }
            }

            ShapeSlice? slice = null;
            ShapeSliceVariant? variant = null;
            if (!string.IsNullOrEmpty(sectorText) && !TryParseSector(sectorText, out slice, out variant))
            {
                error = $"\"{sectorText}\" is not a sector; use full, half, quarter, quarter2 or eighth.";
                return null;
            }

            ShapeThickness? thickness = null;
            var anyRing = false;
            if (!string.IsNullOrEmpty(thicknessText))
            {
                anyRing = string.Equals(thicknessText, Ring, StringComparison.OrdinalIgnoreCase);
                if (!anyRing)
                {
                    if (!Enum.TryParse(thicknessText, true, out ShapeThickness parsed))
                    {
                        error = $"\"{thicknessText}\" is not a thickness; use filled, ring, T2, T4, T8, T16 or T32.";
                        return null;
                    }

                    thickness = parsed;
                }
            }

            var facets = new ShapeFacetFilter(form, slice, variant, thickness);
            var entries = new List<AgentShapeEntry>();

            foreach (var parameters in ShapeCatalogService.EnumerateCatalog())
            {
                if (!facets.Accepts(parameters)) continue;
                if (anyRing && !parameters.IsRing) continue;

                var name = ShapeCatalogService.GetName(parameters);
                var display = ShapeCatalogService.GetDisplayName(parameters);
                if (!NameMatches(nameFragment, name, display)) continue;

                entries.Add(new AgentShapeEntry(ShapeCatalogService.ToShapeId(parameters), name, display, false));
            }

            // The level's own shapes carry no form, sector or thickness, so only a name can find them.
            if (level != null && form == null && slice == null && thickness == null && !anyRing)
            {
                foreach (var shape in level.Resources.CompositeShapes.Values.OrderBy(s => s.ShapeId.value))
                {
                    if (!NameMatches(nameFragment, shape.ShapeName, null)) continue;
                    entries.Add(new AgentShapeEntry(shape.ShapeId, shape.ShapeName, null, true));
                }
            }

            return entries;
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
