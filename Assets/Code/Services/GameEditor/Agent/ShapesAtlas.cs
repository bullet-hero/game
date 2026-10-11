using System;
using System.Collections.Generic;
using System.Globalization;
using BH.SDK.Agent;
using BH.SDK.Agent.Imaging;
using BH.SDK.Agent.Messages;
using BH.SDK.Models.Resources;
using BH.Services.GameEditor.Agent.Read;
using BH.Services.Shared;
using BH.Services.Shared.Agent;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Agent
{
    /// <summary> How many atlas cells fit one image, laid out the way <see cref="ContactSheet"/> lays them.
    /// </summary>
    public static class AtlasLayout
    {
        /// <summary> Cells per page for an image no side of which exceeds <paramref name="maxSide"/>; the cell
        /// shrinks below <paramref name="cellSize"/> only when one would not fit at all. </summary>
        public static int Capacity(int maxSide, int cellSize, int padding, int labelHeight, out int cell,
            out int columns, out int rows)
        {
            cell = Math.Max(8, Math.Min(cellSize, maxSide - 2 * padding - labelHeight));
            columns = Math.Max(1, (maxSide - padding) / (cell + padding));
            rows = Math.Max(1, (maxSide - padding) / (cell + labelHeight + padding));
            return columns * rows;
        }
    }

    /// <summary> <c>shapes.atlas</c>: the shapes a <c>shapes.find</c> filter matches, drawn in numbered cells
    /// on one contact sheet, a page at a time. Pages are cached for the session. </summary>
    public sealed class ShapesAtlas
    {
        private const int Margin = 4;

        private static readonly Pixel Background = new(24, 24, 28, 255);
        private static readonly Pixel CellBackground = new(44, 44, 52, 255);
        private static readonly Pixel Fill = new(230, 230, 235, 255);
        private static readonly Pixel LabelColor = new(255, 255, 255, 255);

        private readonly GameData _gameData;
        private readonly EditorAgentSession _session;
        private readonly Dictionary<string, Page> _cache = new();
        private string _cacheSession;

        private sealed class Page
        {
            public byte[] Png;
            public int Width;
            public int Height;
            public bool HasLevelShapes;
            public int Revision;
        }

        public ShapesAtlas(GameData gameData, EditorAgentSession session)
        {
            _gameData = gameData;
            _session = session;
        }

        /// <summary> One page of the atlas. </summary>
        /// <exception cref="AgentException"> <c>invalid_params</c> for a filter the catalog does not have.
        /// </exception>
        public ShapesAtlasResult Render(ShapesAtlasRequest request, int maxSide)
        {
            var entries = AgentShapeLines.Entries(_gameData.Level, request.Form, request.Sector, request.Thickness,
                request.Name, out var error);
            if (entries == null) throw new AgentException(AgentErrorCode.InvalidParams, error);

            var padding = ContactSheet.DefaultPadding;
            var capacity = AtlasLayout.Capacity(maxSide, AgentRules.AtlasCellSize, padding,
                padding + PixelFont.MeasureHeight(), out var cell, out var columns, out _);

            var offset = Math.Min(Math.Max(0, request.Offset ?? 0), entries.Count);
            var limit = Math.Min(Math.Max(1, request.Limit ?? capacity), capacity);
            var end = Math.Min(entries.Count, offset + limit);

            var result = new ShapesAtlasResult { Total = entries.Count, Offset = offset };
            var hasLevelShapes = false;
            for (var i = offset; i < end; i++)
            {
                result.Lines.Add($"{i + 1} {AgentShapeLines.Line(entries[i])}");
                hasLevelShapes |= entries[i].OwnedByLevel;
            }

            if (end == offset)
            {
                result.Legend = $"no shapes on this page ({entries.Count} match the filter).";
                return result;
            }

            var page = Cached(request, offset, end, maxSide, hasLevelShapes)
                       ?? Draw(entries, offset, end, cell, columns, hasLevelShapes);
            Store(request, offset, end, maxSide, page);

            result.Png = Convert.ToBase64String(page.Png);
            result.Width = page.Width;
            result.Height = page.Height;
            result.Legend = string.Format(CultureInfo.InvariantCulture,
                "shapes {0}-{1} of {2}; each cell is the shape's unit square (y up), the number under it is the " +
                "line naming it; a red cross means no geometry is loaded for that shape.",
                offset + 1, end, entries.Count);
            return result;
        }

        private Page Draw(List<AgentShapeEntry> entries, int offset, int end, int cell, int columns,
            bool hasLevelShapes)
        {
            var composite = _gameData.LevelState.CompositeShapes.CompositeShapes;
            var images = new List<Raster>(end - offset);
            var labels = new List<string>(end - offset);
            var inner = cell - 2 * Margin;

            for (var i = offset; i < end; i++)
            {
                var image = new Raster(cell, cell);
                image.Clear(CellBackground);

                if (composite.TryGetSlice(entries[i].Id, out var slice) && slice.Length > 0)
                {
                    foreach (var triangle in slice)
                    {
                        var a = ToCell(triangle.point1, inner);
                        var b = ToCell(triangle.point2, inner);
                        var c = ToCell(triangle.point3, inner);
                        image.FillTriangle(a.x, a.y, b.x, b.y, c.x, c.y, Fill);
                    }
                }
                else
                {
                    image.DrawLine(Margin, Margin, cell - Margin, cell - Margin, AgentRules.HazardColor);
                    image.DrawLine(Margin, cell - Margin, cell - Margin, Margin, AgentRules.HazardColor);
                }

                images.Add(image);
                labels.Add((i + 1).ToString(CultureInfo.InvariantCulture));
            }

            var sheet = ContactSheet.Compose(images, labels, Math.Min(columns, images.Count), Background, LabelColor);
            return new Page
            {
                Png = PngEncoder.Encode(sheet),
                Width = sheet.Width,
                Height = sheet.Height,
                HasLevelShapes = hasLevelShapes,
                Revision = _session.Revision,
            };
        }

        // Built-in shapes never change; a page holding the level's own is redrawn once the revision moved.
        private Page Cached(ShapesAtlasRequest request, int offset, int end, int maxSide, bool hasLevelShapes)
        {
            if (_cacheSession != _session.SessionId)
            {
                _cache.Clear();
                _cacheSession = _session.SessionId;
            }

            if (!_cache.TryGetValue(Key(request, offset, end, maxSide), out var page)) return null;
            if (hasLevelShapes != page.HasLevelShapes) return null;
            return page.HasLevelShapes && page.Revision != _session.Revision ? null : page;
        }

        private void Store(ShapesAtlasRequest request, int offset, int end, int maxSide, Page page)
            => _cache[Key(request, offset, end, maxSide)] = page;

        private static string Key(ShapesAtlasRequest request, int offset, int end, int maxSide)
            => $"{request.Form}|{request.Sector}|{request.Thickness}|{request.Name}|{offset}|{end}|{maxSide}";

        private static float2 ToCell(float2 unit, int inner)
            => new((unit.x + 0.5f) * inner + Margin, (0.5f - unit.y) * inner + Margin);
    }
}
