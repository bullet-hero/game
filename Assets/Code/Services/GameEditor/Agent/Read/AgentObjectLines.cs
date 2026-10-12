using System;
using System.Collections.Generic;
using System.Text;
using BH.Core.Extensions;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.SDK.Services.Shapes;
using BH.SDK.Utils;

namespace BH.Services.GameEditor.Agent.Read
{
    /// <summary> What <c>level.outline</c> and <c>object.query</c> keep: every member is optional. </summary>
    public readonly struct ObjectFilter
    {
        public readonly string Type;
        public readonly string Name;
        public readonly int? From;
        public readonly int? To;

        public ObjectFilter(string type, string name, int? from, int? to)
        {
            Type = type;
            Name = name;
            From = from;
            To = to;
        }
    }

    /// <summary> The outline line of an object and the walk that finds the objects to print. Pure over an
    /// <see cref="IObjectScope"/>, so every rule is testable without a running editor. </summary>
    public static class AgentObjectLines
    {
        public const string Rect = "Rect";
        public const string Shape = "Shape";
        public const string Text = "Text";
        public const string Effect = "Effect";
        public const string Prefab = "Prefab";

        private const int TextPreview = 24;

        public static readonly IReadOnlyList<string> TypeNames = new[] { Rect, Shape, Text, Effect, Prefab };

        public static string TypeOf(RectObject obj) => obj switch
        {
            ShapeObject => Shape,
            TextObject => Text,
            EffectObject => Effect,
            PrefabObject => Prefab,
            _ => Rect,
        };

        /// <summary> A type name as a client writes it (<c>shape</c>, <c>ShapeObject</c>) to the canonical one.
        /// </summary>
        public static bool TryParseType(string text, out string canonical)
        {
            canonical = null;
            if (string.IsNullOrWhiteSpace(text)) return false;

            var trimmed = text.Trim();
            if (trimmed.EndsWith("Object", StringComparison.OrdinalIgnoreCase))
                trimmed = trimmed.Substring(0, trimmed.Length - "Object".Length);

            foreach (var name in TypeNames)
            {
                if (!string.Equals(name, trimmed, StringComparison.OrdinalIgnoreCase)) continue;
                canonical = name;
                return true;
            }

            return false;
        }

        /// <summary> Direct children by parent id, and the roots: objects whose parent is not an object of this
        /// scope. Every list is in id order, so a page is the same page twice. </summary>
        public static Dictionary<ObjectId, List<RectObject>> BuildChildren(IObjectScope scope,
            out List<RectObject> roots)
        {
            var children = new Dictionary<ObjectId, List<RectObject>>();
            roots = new List<RectObject>();

            foreach (var pair in scope.Objects)
            {
                var obj = pair.Value;
                var parentId = obj.ParentObjectId;

                if (parentId.IsNotNull() && scope.Objects.ContainsKey(parentId))
                {
                    if (!children.TryGetValue(parentId, out var list))
                        children[parentId] = list = new List<RectObject>();
                    list.Add(obj);
                }
                else
                {
                    roots.Add(obj);
                }
            }

            var byId = Comparer<RectObject>.Create((a, b) => a.ObjectId.value.CompareTo(b.ObjectId.value));
            roots.Sort(byId);
            foreach (var list in children.Values) list.Sort(byId);
            return children;
        }

        /// <summary> The objects the outline prints, depth-first, each with its depth below the start. A
        /// filter hides a line but never stops the descent. </summary>
        public static List<(RectObject Object, int Depth)> Walk(IObjectScope scope, ObjectId? parent,
            int? depth, in ObjectFilter filter, Dictionary<ObjectId, List<RectObject>> children,
            List<RectObject> roots, Dictionary<ObjectId, FrameSpan> cache)
        {
            var found = new List<(RectObject, int)>();
            var start = parent.HasValue
                ? (children.TryGetValue(parent.Value, out var own) ? own : new List<RectObject>())
                : roots;

            // An explicit stack: a level can be as deep as MaxObjectDepth and as wide as it likes.
            var stack = new Stack<(RectObject Object, int Depth)>();
            for (var i = start.Count - 1; i >= 0; i--) stack.Push((start[i], 0));

            while (stack.Count > 0)
            {
                var (obj, level) = stack.Pop();
                if (Matches(scope, obj, filter, cache)) found.Add((obj, level));

                if (depth.HasValue && level + 1 >= depth.Value) continue;
                if (!children.TryGetValue(obj.ObjectId, out var kids)) continue;
                for (var i = kids.Count - 1; i >= 0; i--) stack.Push((kids[i], level + 1));
            }

            return found;
        }

        /// <summary> Every object of the scope the filter keeps, flat, in id order. </summary>
        public static List<RectObject> Select(IObjectScope scope, ObjectId? parent, in ObjectFilter filter,
            Dictionary<ObjectId, List<RectObject>> children, Dictionary<ObjectId, FrameSpan> cache)
        {
            var found = new List<RectObject>();

            IEnumerable<RectObject> source;
            if (parent.HasValue)
                source = children.TryGetValue(parent.Value, out var own) ? own : new List<RectObject>();
            else source = scope.Objects.Values;

            foreach (var obj in source)
                if (Matches(scope, obj, filter, cache))
                    found.Add(obj);

            found.Sort((a, b) => a.ObjectId.value.CompareTo(b.ObjectId.value));
            return found;
        }

        public static bool Matches(IObjectScope scope, RectObject obj, in ObjectFilter filter,
            Dictionary<ObjectId, FrameSpan> cache)
        {
            if (filter.Type != null && TypeOf(obj) != filter.Type) return false;

            if (!string.IsNullOrEmpty(filter.Name)
                && (obj.Name == null || obj.Name.IndexOf(filter.Name, StringComparison.OrdinalIgnoreCase) < 0))
                return false;

            if (!filter.From.HasValue && !filter.To.HasValue) return true;

            // "Playing" is the resolved span: an object clipped away plays at no time at all.
            if (!FrameSpanFitMath.TryResolve(scope, obj.ObjectId, cache, out var played)) return false;
            if (filter.From.HasValue && played.LastFrame < filter.From.Value) return false;
            if (filter.To.HasValue && played.StartFrame > filter.To.Value) return false;
            return true;
        }

        /// <summary> <c>#12 Shape "boss-ring" L5(+2) f120+60 shape:Circle_S2_T8 collider:Circle kids:3</c>,
        /// indented by depth; a shape with no collider names none. </summary>
        public static string Line(Level level, IObjectScope scope, RectObject obj, int depth, int kids,
            Dictionary<ObjectId, FrameSpan> cache)
        {
            var builder = new StringBuilder(96);
            builder.Append(' ', depth * 2);
            builder.Append('#').Append(obj.ObjectId.value).Append(' ').Append(TypeOf(obj));
            builder.Append(" \"").Append(Quote(obj.Name)).Append('"');

            var effective = LayerMath.GetGlobalLayer(obj, scope);
            builder.Append(" L").Append(effective);
            if (obj.Layer != effective) builder.Append('(').Append(obj.Layer.ToString("+0;-0;+0")).Append(')');

            builder.Append(" f").Append(obj.Span.StartFrame).Append('+').Append(obj.Span.FrameDuration);

            switch (obj)
            {
                case ShapeObject shape:
                    builder.Append(" shape:").Append(ShapeName(level, shape.ShapeId));
                    if (shape.ColliderId.IsEnabled())
                        builder.Append(" collider:").Append(ShapeName(level, shape.ColliderId));
                    break;
                case TextObject text:
                    builder.Append(" text:\"").Append(Preview(AgentText.Of(text.Text))).Append('"');
                    break;
                case EffectObject effect:
                    builder.Append(" effect:").Append(EffectName(level, effect));
                    break;
                case PrefabObject prefab:
                    builder.Append(" prefab:").Append(prefab.PrefabId.value);
                    break;
            }

            if (kids > 0) builder.Append(" kids:").Append(kids);
            if (!obj.Active) builder.Append(" [inactive]");
            if (!FrameSpanFitMath.TryResolve(scope, obj.ObjectId, cache, out _)) builder.Append(" [not playing]");
            return builder.ToString();
        }

        /// <summary> The catalog name of a built-in shape, a level shape's own name, else its id. </summary>
        public static string ShapeName(Level level, ShapeId shapeId)
        {
            if (ShapeCatalogService.TryDecode(shapeId, out var parameters))
                return ShapeCatalogService.GetName(parameters);

            if (level?.Resources?.CompositeShapes != null
                && level.Resources.CompositeShapes.TryGetValue(shapeId, out var shape)
                && !string.IsNullOrEmpty(shape.ShapeName))
                return Quote(shape.ShapeName).Replace(' ', '_');

            return shapeId.value.ToString();
        }

        private static string EffectName(Level level, EffectObject effect)
        {
            if (!effect.EffectId.IsEnabled()) return "none";
            if (level?.Resources?.Effects != null
                && level.Resources.Effects.TryGetValue(effect.EffectId, out var data)
                && !string.IsNullOrEmpty(data.Name))
                return Quote(data.Name).Replace(' ', '_');

            return effect.EffectId.value.ToString();
        }

        private static string Quote(string text) => (text ?? string.Empty).Replace("\"", "'");

        private static string Preview(string text)
        {
            text = Quote(text).Replace('\n', ' ').Replace('\r', ' ');
            return text.Length <= TextPreview ? text : text.Substring(0, TextPreview) + "...";
        }
    }

    /// <summary> A localized text as one plain string, the default language first. </summary>
    public static class AgentText
    {
        public static string Of(BH.SDK.Models.Interfaces.Values.IString value)
            => value == null ? string.Empty : value.ToStringItem(ValueRules.DefaultLanguageCode) ?? string.Empty;
    }
}