using System.Collections.Generic;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.SDK.Utils;
using BH.SDK.Validations;

namespace BH.Services.Shared.Avatars
{
    // Cells hold one part per filled cell in mask-bit order, so filling or emptying a cell shifts every
    // later entry. Every edit here keeps Mask, Cells, Parts and Colors consistent with each other.

    /// <summary> What the skin editor does to a skin, as pure in-place edits. None checks the whole skin:
    /// <see cref="FirstError"/> says whether the result is drawable. </summary>
    public static class AvatarSkinEditing
    {
        /// <summary> The part index of the cell at <paramref name="column"/>, <paramref name="row"/> (row 0 at
        /// the bottom); -1 when the cell is empty or outside the grid. </summary>
        public static int PartAt(AvatarSkin skin, int column, int row)
        {
            if (!InGrid(skin, column, row) || !AvatarSkinMask.Has(skin.Mask, column, row)) return -1;
            var rank = AvatarSkinMask.RankOf(skin.Mask, column, row);
            return skin.Cells.Count == 0 ? 0 : skin.Cells[rank];
        }

        /// <summary> Fills the cell with <paramref name="part"/>, or repaints it. False when nothing changed or
        /// the cell or the part does not exist. </summary>
        public static bool Paint(AvatarSkin skin, int column, int row, int part)
        {
            if (!InGrid(skin, column, row) || part < 0 || part >= skin.Parts.Count) return false;

            ExpandCells(skin);
            if (AvatarSkinMask.Has(skin.Mask, column, row))
            {
                var rank = AvatarSkinMask.RankOf(skin.Mask, column, row);
                if (skin.Cells[rank] == part) return false;
                skin.Cells[rank] = part;
                return true;
            }

            var bit = AvatarSkinMask.Bit(column, row);
            skin.Cells.Insert(AvatarSkinMask.Count(skin.Mask & (bit - 1)), part);
            skin.Mask |= bit;
            return true;
        }

        /// <summary> Empties the cell. False when it already was. </summary>
        public static bool Erase(AvatarSkin skin, int column, int row)
        {
            if (!InGrid(skin, column, row) || !AvatarSkinMask.Has(skin.Mask, column, row)) return false;

            ExpandCells(skin);
            skin.Cells.RemoveAt(AvatarSkinMask.RankOf(skin.Mask, column, row));
            skin.Mask &= ~AvatarSkinMask.Bit(column, row);
            return true;
        }

        /// <summary> Sets the grid to <paramref name="columns"/> x <paramref name="rows"/>, clamped to the
        /// rules; cells that still fit keep their place from the bottom-left. </summary>
        public static void Resize(AvatarSkin skin, int columns, int rows)
        {
            columns = Clamp(columns, AvatarSkinRules.MinGridSide, AvatarSkinRules.MaxGridSide);
            rows = Clamp(rows, AvatarSkinRules.MinGridSide, AvatarSkinRules.MaxGridSide);
            ExpandCells(skin);

            var keep = AvatarSkinMask.Full(columns, rows);
            var cells = new List<int>(skin.Cells.Count);
            var rank = 0;
            for (var bit = 0; bit < AvatarSkinRules.MaxCellCount; bit++)
            {
                if ((skin.Mask & (1UL << bit)) == 0) continue;
                if ((keep & (1UL << bit)) != 0) cells.Add(skin.Cells[rank]);
                rank++;
            }

            skin.Columns = columns;
            skin.Rows = rows;
            skin.Mask &= keep;
            skin.Cells = cells;
        }

        // Baked: a mesh of the skin's own is turned in its vertices, so the file holds the turned body, not a
        // turn stacked on it. A mirrored part draws R * M * mesh, so its mesh turns the other way. A
        // catalogue shape cannot be re-drawn, so it takes the quarter through its part's rotation.

        /// <summary> Turns the whole skin a quarter and bakes the turn in: the grid, every cell, and every
        /// mesh of the skin's own. Counter-clockwise unless <paramref name="clockwise"/>. </summary>
        public static void Rotate(AvatarSkin skin, bool clockwise)
        {
            ExpandCells(skin);
            int columns = skin.Columns, rows = skin.Rows;
            var turned = new List<(int Bit, int Part)>(skin.Cells.Count);
            var rank = 0;
            for (var row = 0; row < rows; row++)
            for (var column = 0; column < columns; column++)
            {
                if (!AvatarSkinMask.Has(skin.Mask, column, row)) continue;
                var part = skin.Cells[rank++];
                var (x, y) = clockwise ? (row, columns - 1 - column) : (rows - 1 - row, column);
                turned.Add((y * AvatarSkinRules.MaxGridSide + x, part));
            }

            turned.Sort((a, b) => a.Bit.CompareTo(b.Bit));
            skin.Columns = rows;
            skin.Rows = columns;
            skin.Mask = 0UL;
            skin.Cells = new List<int>(turned.Count);
            foreach (var (bit, part) in turned)
            {
                skin.Mask |= 1UL << bit;
                skin.Cells.Add(part);
            }

            var quarter = clockwise ? -1 : 1;
            var baked = new Dictionary<(ShapeId, bool), ShapeId>();
            foreach (var part in skin.Parts)
            {
                var mesh = skin.Meshes.Find(candidate => candidate.Id == part.Shape);
                if (mesh == null)
                {
                    part.Rotation = Turned(part.Rotation, quarter * 90f);
                    continue;
                }

                var key = (mesh.Id, part.Mirror);
                if (!baked.TryGetValue(key, out var id))
                {
                    id = ShapeId.NewId();
                    skin.Meshes.Add(new AvatarSkinShape(id, Quarter(mesh.Vertices, part.Mirror ? -quarter : quarter),
                        new List<int>(mesh.Indices)));
                    baked[key] = id;
                }

                part.Shape = id;
            }

            RemoveUnusedMeshes(skin);
        }

        private static float Turned(float rotation, float by)
        {
            var turned = (rotation + by) % 360f;
            return turned < 0f ? turned + 360f : turned;
        }

        // A quarter counter-clockwise (+1) or clockwise (-1): exact, so a turn and its undo cancel.
        private static List<Vector2Value> Quarter(List<Vector2Value> vertices, int direction)
        {
            var turned = new List<Vector2Value>(vertices.Count);
            foreach (var vertex in vertices)
                turned.Add(direction > 0 ? new Vector2Value(-vertex.Y, vertex.X) : new Vector2Value(vertex.Y, -vertex.X));
            return turned;
        }

        /// <summary> Appends <paramref name="part"/> and returns its index; -1 when the skin has
        /// <see cref="AvatarSkinRules.MaxParts"/>. </summary>
        public static int AddPart(AvatarSkin skin, AvatarSkinPart part)
        {
            if (skin.Parts.Count >= AvatarSkinRules.MaxParts) return -1;
            skin.Parts.Add(part);
            return skin.Parts.Count - 1;
        }

        /// <summary> Removes part <paramref name="index"/>; its cells take part 0 of what is left. False for
        /// the last part, which a skin cannot lose. </summary>
        public static bool RemovePart(AvatarSkin skin, int index)
        {
            if (index < 0 || index >= skin.Parts.Count || skin.Parts.Count <= 1) return false;

            ExpandCells(skin);
            skin.Parts.RemoveAt(index);
            for (var i = 0; i < skin.Cells.Count; i++)
            {
                if (skin.Cells[i] == index) skin.Cells[i] = 0;
                else if (skin.Cells[i] > index) skin.Cells[i]--;
            }

            return true;
        }

        /// <summary> Appends <paramref name="color"/>. False when the skin has
        /// <see cref="AvatarSkinRules.MaxColors"/>. </summary>
        public static bool AddColor(AvatarSkin skin, Color4Value color)
        {
            if (skin.Colors.Count >= AvatarSkinRules.MaxColors) return false;
            skin.Colors.Add(color);
            return true;
        }

        /// <summary> Removes colour <paramref name="index"/>; parts in it take colour 0 of what is left.
        /// False for the last colour. </summary>
        public static bool RemoveColor(AvatarSkin skin, int index)
        {
            if (index < 0 || index >= skin.Colors.Count || skin.Colors.Count <= 1) return false;

            skin.Colors.RemoveAt(index);
            foreach (var part in skin.Parts)
            {
                if (part.Color == index) part.Color = 0;
                else if (part.Color > index) part.Color--;
            }

            return true;
        }

        /// <summary> Adds a mesh of the skin's own and returns its id; <see cref="ShapeId.Null"/> when the skin
        /// has <see cref="AvatarSkinRules.MaxMeshes"/>. </summary>
        public static ShapeId AddMesh(AvatarSkin skin, List<Vector2Value> vertices, List<int> indices)
        {
            if (skin.Meshes.Count >= AvatarSkinRules.MaxMeshes) return ShapeId.Null;

            var id = ShapeId.NewId();
            skin.Meshes.Add(new AvatarSkinShape(id, vertices, indices));
            return id;
        }

        /// <summary> Replaces the geometry of mesh <paramref name="id"/>. False when the skin has no such mesh.
        /// </summary>
        public static bool ReplaceMesh(AvatarSkin skin, ShapeId id, List<Vector2Value> vertices, List<int> indices)
        {
            var mesh = skin.Meshes.Find(candidate => candidate.Id == id);
            if (mesh == null) return false;

            mesh.Vertices = vertices;
            mesh.Indices = indices;
            return true;
        }

        /// <summary> Drops every mesh no part draws; returns how many went. </summary>
        public static int RemoveUnusedMeshes(AvatarSkin skin)
        {
            var used = new HashSet<ShapeId>();
            foreach (var part in skin.Parts) used.Add(part.Shape);
            return skin.Meshes.RemoveAll(mesh => !used.Contains(mesh.Id));
        }

        /// <summary> The first reason <paramref name="skin"/> cannot be worn, or null when it can. </summary>
        public static string FirstError(AvatarSkin skin)
        {
            var errors = AvatarSkinValidation.Validate(skin);
            return errors.Count == 0 ? null : errors[0];
        }

        // An empty Cells means part 0 everywhere; an edit needs one entry per filled cell to move.
        private static void ExpandCells(AvatarSkin skin)
        {
            var filled = AvatarSkinMask.Count(skin.Mask);
            if (skin.Cells.Count == filled) return;

            skin.Cells.Clear();
            for (var i = 0; i < filled; i++) skin.Cells.Add(0);
        }

        private static bool InGrid(AvatarSkin skin, int column, int row) =>
            column >= 0 && row >= 0 && column < skin.Columns && row < skin.Rows;

        private static int Clamp(int value, int min, int max) => value < min ? min : value > max ? max : value;
    }
}
