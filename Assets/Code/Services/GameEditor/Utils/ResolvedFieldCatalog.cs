using System.Collections.Generic;
using BH.SDK.Models.Enums;
using BH.Services.GameEditor.Models;

namespace BH.Services.GameEditor.Utils
{
    // Which rows the Resolved foldout has for an object type, in what order, called what, and
    // falling back to what. Everything about a row that is not a number read out of the frame.
    //
    // EVERY LOCALIZATION KEY IS A WHOLE LITERAL. LocalizationKeyAudit scans source for whole
    // strings, so a key composed out of a prefix and a member name is invisible to it and ships as
    // a blank label - the same rule InspectorAudioView's FieldSpec keys follow.
    //
    // WHAT A ROW FALLS BACK TO IS NOT HERE. An unanimated field takes defaults/TransformDefaults/
    // TextRules, and the readout used to spell that beside the value; the caption is gone (it did
    // not fit a docked panel) and the state square carries the same fact in one glyph. Restating
    // those numbers here now would be a second copy that answers nobody.

    /// <summary> The row set of the inspector's Resolved foldout, per <see cref="ObjectType"/>. </summary>
    public static class ResolvedFieldCatalog
    {
        public const string KeyPosition = "editor_inspector-resolved_position";
        public const string KeyRotation = "editor_inspector-resolved_rotation";
        public const string KeyScale = "editor_inspector-resolved_scale";
        public const string KeySize = "editor_inspector-resolved_size";
        public const string KeyAnchorMin = "editor_inspector-resolved_anchor-min";
        public const string KeyAnchorMax = "editor_inspector-resolved_anchor-max";
        public const string KeyPivot = "editor_inspector-resolved_pivot";
        public const string KeyColor = "editor_inspector-resolved_color";
        public const string KeyUV = "editor_inspector-resolved_uv";
        public const string KeyFontSize = "editor_inspector-resolved_font-size";
        public const string KeyFillment = "editor_inspector-resolved_fillment";
        public const string KeyAppearing = "editor_inspector-resolved_appearing";

        public const string KeyGlobalLayer = "editor_inspector-resolved_global-layer";
        public const string KeyActive = "editor_inspector-resolved_active";
        public const string KeyGlobalPosition = "editor_inspector-resolved_global-position";
        public const string KeyGlobalRotation = "editor_inspector-resolved_global-rotation";
        public const string KeyGlobalScale = "editor_inspector-resolved_global-scale";
        public const string KeyGlobalSize = "editor_inspector-resolved_global-size";

        private static readonly ResolvedField[] Rect = BuildRect();
        private static readonly ResolvedField[] Shape = BuildShape();
        private static readonly ResolvedField[] Text = BuildText();

        /// <summary> The rows one object type carries, transform first, composed values last. </summary>
        public static IReadOnlyList<ResolvedField> For(ObjectType type) => type switch
        {
            ObjectType.ShapeObject => Shape,
            ObjectType.TextObject => Text,
            _ => Rect,
        };

        // A row is kept only when EVERY selected type carries it. The union was the other option and
        // it lies: a UV row shown for a selection holding a TextObject would spell a value half the
        // selection does not have, which is the exact disagreement between the panel and the screen
        // this foldout exists to remove.

        /// <summary> The rows common to every selected type, written into <paramref name="reuse"/>. </summary>
        public static void Intersect(IReadOnlyList<ObjectType> types, List<ResolvedField> reuse)
        {
            reuse.Clear();
            if (types == null || types.Count == 0) return;

            var first = For(types[0]);
            for (var i = 0; i < first.Count; i++)
            {
                var field = first[i];
                var shared = true;

                for (var t = 1; t < types.Count && shared; t++)
                    shared = Carries(For(types[t]), field.LabelKey);

                if (shared) reuse.Add(field);
            }
        }

        private static bool Carries(IReadOnlyList<ResolvedField> fields, string labelKey)
        {
            for (var i = 0; i < fields.Count; i++)
                if (fields[i].LabelKey == labelKey) return true;
            return false;
        }

        private static ResolvedField[] BuildRect()
        {
            var rows = new List<ResolvedField>(13);
            AddTransform(rows);
            AddComposed(rows);
            return rows.ToArray();
        }

        private static ResolvedField[] BuildShape()
        {
            var rows = new List<ResolvedField>(15);
            AddTransform(rows);
            rows.Add(Local(KeyTrack.Color, KeyColor, ResolvedValueKind.Color4X4));
            rows.Add(Local(KeyTrack.UV, KeyUV, ResolvedValueKind.UV));
            AddComposed(rows);
            return rows.ToArray();
        }

        private static ResolvedField[] BuildText()
        {
            var rows = new List<ResolvedField>(17);
            AddTransform(rows);
            rows.Add(Local(KeyTrack.Color, KeyColor, ResolvedValueKind.Color4));
            rows.Add(Local(KeyTrack.FontSize, KeyFontSize, ResolvedValueKind.FontSize));
            rows.Add(Local(KeyTrack.Fillment, KeyFillment, ResolvedValueKind.Fraction));
            rows.Add(Local(KeyTrack.Appearing, KeyAppearing, ResolvedValueKind.Fraction));
            AddComposed(rows);
            return rows.ToArray();
        }

        private static void AddTransform(List<ResolvedField> rows)
        {
            // The order LocalTracks.ObjectTracksOrder already uses, so this panel and the Local
            // timeline's lanes read top to bottom the same way.
            rows.Add(Local(KeyTrack.Position, KeyPosition, ResolvedValueKind.Float2));
            rows.Add(Local(KeyTrack.Rotation, KeyRotation, ResolvedValueKind.Angle));
            rows.Add(Local(KeyTrack.Scale, KeyScale, ResolvedValueKind.Float2));
            rows.Add(Local(KeyTrack.Size, KeySize, ResolvedValueKind.Float2));
            rows.Add(Local(KeyTrack.AnchorMin, KeyAnchorMin, ResolvedValueKind.Float2));
            rows.Add(Local(KeyTrack.AnchorMax, KeyAnchorMax, ResolvedValueKind.Float2));
            rows.Add(Local(KeyTrack.Pivot, KeyPivot, ResolvedValueKind.Float2));
        }

        // Everything below the keyframed half: the summed layer, the inherited Active, and the
        // parent-composed transform. None of them is keyframed by anything, so none carries an
        // indicator - and none has a default worth naming, since an object with no ancestors simply
        // reads back its own local answer.
        private static void AddComposed(List<ResolvedField> rows)
        {
            rows.Add(Meta(KeyGlobalLayer, ResolvedValueKind.Layer, ResolvedComposed.GlobalLayer));
            rows.Add(Meta(KeyActive, ResolvedValueKind.Bool, ResolvedComposed.GlobalActive));
            rows.Add(Global(KeyGlobalPosition, ResolvedValueKind.Float2, ResolvedComposed.GlobalPosition));
            rows.Add(Global(KeyGlobalRotation, ResolvedValueKind.Angle, ResolvedComposed.GlobalRotation));
            rows.Add(Global(KeyGlobalScale, ResolvedValueKind.Float2, ResolvedComposed.GlobalScale));
            rows.Add(Global(KeyGlobalSize, ResolvedValueKind.Float2, ResolvedComposed.GlobalSize));
        }

        private static ResolvedField Local(KeyTrack track, string labelKey, ResolvedValueKind kind)
            => new(track, true, ResolvedSpace.Local, ResolvedComposed.None, labelKey, kind);

        private static ResolvedField Meta(string labelKey, ResolvedValueKind kind, ResolvedComposed composed)
            => new(default, false, ResolvedSpace.Meta, composed, labelKey, kind);

        private static ResolvedField Global(string labelKey, ResolvedValueKind kind, ResolvedComposed composed)
            => new(default, false, ResolvedSpace.Global, composed, labelKey, kind);
    }
}
