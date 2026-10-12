using System;
using System.Collections.Generic;
using System.Linq;
using BH.Core;
using BH.GameEditor.Agent;
using BH.GameEditor.Base;
using BH.GameEditor.Operations.Objects;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Text;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Rules;

namespace BH.Services.GameEditor.Agent.Steps
{
    /// <summary> <c>textstyle</c>: how a text object sets its text - font, alignment, wrapping and the
    /// appearing mask. A font is a level font or one of the game's, by id or name. </summary>
    public sealed class TextStyleStep : AgentStep
    {
        public AgentObjectRef Target;
        public string Font;
        public TextObjectHorizontalAlignment? Align;
        public TextObjectVerticalAlignment? VerticalAlign;
        public bool? Wrap;
        public string Mask;

        public override string Verb => "textstyle";

        public override bool TryPrepare(AgentStepContext ctx, Level level, LevelMeta meta, ref LevelState state,
            List<LevelEditorOperation> children, out string error)
        {
            if (!ctx.TryResolveObject(Target, out var id, out var obj, out error)) return false;
            if (obj is not TextObject text)
            {
                error = $"{Target} is not a text object.";
                return false;
            }

            if (Font != null)
            {
                if (!TryFindFont(ctx, level, Font, out var fontId, out error)) return false;

                var font = ctx.Pool.Get<OpLevelObjectFontId>();
                font.Init(id, fontId);
                children.Add(font);
            }

            if (Align.HasValue || VerticalAlign.HasValue)
            {
                var alignment = ctx.Pool.Get<OpLevelObjectAlignment>();
                alignment.Init(id, Align ?? text.HorizontalAlignment, VerticalAlign ?? text.VerticalAlignment);
                children.Add(alignment);
            }

            if (Wrap.HasValue)
            {
                var wrap = ctx.Pool.Get<OpLevelObjectWordWrap>();
                wrap.Init(id, Wrap.Value);
                children.Add(wrap);
            }

            if (Mask != null)
            {
                if (Mask.Length == 0)
                {
                    error = "mask needs at least one character.";
                    return false;
                }

                var mask = ctx.Pool.Get<OpLevelObjectTextAppearingMask>();
                mask.Init(id, ClampText(ctx, "mask", Mask, TextRules.MaxAppearingMask));
                children.Add(mask);
            }

            return true;
        }

        /// <summary> A level font by id or file name, or a game font by id or name. </summary>
        public static bool TryFindFont(AgentStepContext ctx, Level level, string text, out FontResourceId fontId,
            out string error)
        {
            error = null;
            var fonts = level.Resources.Fonts;
            if (int.TryParse(text, out var number))
            {
                var byNumber = new FontResourceId(number);
                fontId = byNumber;
                if (fonts.ContainsKey(byNumber) || ctx.GameFonts.Any(p => p.Key == byNumber)) return true;

                error = $"there is no font {number}; resources_list fonts prints them.";
                return false;
            }

            var named = fonts.Where(p => string.Equals(ShapeStep.FileName(p.Value), text,
                    StringComparison.OrdinalIgnoreCase))
                .Select(p => p.Key)
                .Concat(ctx.GameFonts.Where(p => string.Equals(p.Value, text, StringComparison.OrdinalIgnoreCase))
                    .Select(p => p.Key))
                .ToList();
            fontId = named.Count == 1 ? named[0] : FontResourceId.Null;
            if (named.Count == 1) return true;

            error = named.Count > 1
                ? $"{named.Count} fonts are named \"{text}\"; give the id."
                : $"no font is named \"{text}\"; resources_list fonts prints them, resource_import adds one.";
            return false;
        }
    }
}
