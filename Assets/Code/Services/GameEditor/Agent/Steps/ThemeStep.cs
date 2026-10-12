using System;
using System.Collections.Generic;
using System.Linq;
using BH.Core;
using BH.GameEditor.Agent;
using BH.GameEditor.Base;
using BH.GameEditor.Operations.Resources;
using BH.SDK.Models;
using BH.SDK.Models.Data;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Rules;

namespace BH.Services.GameEditor.Agent.Steps
{
    /// <summary> <c>theme</c>: a level palette. A ref makes one, copied from <see cref="From"/> (a game
    /// preset or a level theme; the game's first preset when absent); <see cref="Edit"/> rewrites one.
    /// Only the slots given change; a slot is the 0-based index a <c>{"theme": n}</c> colour reads.
    /// </summary>
    public sealed class ThemeStep : AgentStep
    {
        public string Ref;
        public string Edit;
        public string From;
        public string Name;
        public Dictionary<int, Color4Value> Slots = new();

        public override string Verb => "theme";

        public override bool TryPrepare(AgentStepContext ctx, Level level, LevelMeta meta, ref LevelState state,
            List<LevelEditorOperation> children, out string error)
        {
            if (RefuseInTemplate(ctx, Verb, out error)) return false;

            foreach (var slot in Slots.Keys)
                if (slot < 0 || slot >= ValueRules.ThemeCount)
                {
                    error = $"slot {slot} does not exist; a theme has slots 0-{ValueRules.ThemeCount - 1}.";
                    return false;
                }

            if (Edit != null)
            {
                if (!TryFind(ctx, level, Edit, out var editId, out error)) return false;
                if (!level.Resources.Themes.TryGetValue(editId, out var current))
                {
                    error = $"{Edit} is a game preset; a ref with from: \"{Edit}\" makes an editable copy.";
                    return false;
                }

                var update = ctx.Pool.Get<OpLevelUpdateThemeResource>();
                update.Init(editId, Name != null ? ClampText(ctx, "name", Name, ValueRules.MaxEditorName) : current.Name,
                    Apply(Copy(current.Matrix)), current.ColorNames?.ToList());
                children.Add(update);
                return true;
            }

            if (ctx.IsRefDefined(Ref))
            {
                error = $"{Ref} is already used by an earlier op.";
                return false;
            }

            if (level.Resources.Themes.Count >= ResourceRules.MaxThemes)
            {
                error = $"the level already holds {ResourceRules.MaxThemes} themes.";
                return false;
            }

            Color4Value[] source;
            if (From != null)
            {
                if (!TryFind(ctx, level, From, out var fromId, out error)) return false;
                source = level.Resources.Themes.TryGetValue(fromId, out var levelTheme)
                    ? levelTheme.Matrix
                    : ctx.GameThemeMatrices[fromId];
            }
            else source = ctx.GameThemeMatrices.Values.FirstOrDefault() ?? Filled();

            var name = ClampText(ctx, "name", Name ?? Ref.TrimStart('$'), ValueRules.MaxEditorName);
            var theme = new ThemeData(new ThemeId(Guid.NewGuid()), name, Apply(Copy(source)));
            var add = ctx.Pool.Get<OpLevelAddThemeResource>();
            add.Init(theme);
            children.Add(add);
            ctx.DefineTheme(Ref, theme.ThemeId);
            return true;
        }

        /// <summary> A level theme or a game preset by guid, name or a <c>theme</c> ref of this batch.
        /// </summary>
        public static bool TryFind(AgentStepContext ctx, Level level, string text, out ThemeId themeId,
            out string error)
        {
            error = null;
            themeId = default;
            if (text.StartsWith(AgentObjectRef.RefPrefix.ToString()))
            {
                if (ctx.TryResolveThemeRef(text, out themeId)) return true;

                error = $"{text} names no theme an earlier op of this batch made.";
                return false;
            }

            if (Guid.TryParse(text, out var guid))
            {
                themeId = new ThemeId(guid);
                var id = themeId;
                if (level.Resources.Themes.ContainsKey(id) || ctx.GameThemes.Any(p => p.Key == id)) return true;

                error = $"there is no theme {text}; resources_list themes prints them.";
                return false;
            }

            var named = level.Resources.Themes
                .Where(p => string.Equals(p.Value?.Name, text, StringComparison.OrdinalIgnoreCase))
                .Select(p => p.Key)
                .Concat(ctx.GameThemes.Where(p => string.Equals(p.Value, text, StringComparison.OrdinalIgnoreCase))
                    .Select(p => p.Key))
                .ToList();
            if (named.Count == 1)
            {
                themeId = named[0];
                return true;
            }

            error = named.Count > 1
                ? $"{named.Count} themes are named \"{text}\"; give the guid."
                : $"no theme is named \"{text}\"; resources_list themes prints them.";
            return false;
        }

        private Color4Value[] Apply(Color4Value[] matrix)
        {
            foreach (var pair in Slots) matrix[pair.Key] = pair.Value;
            return matrix;
        }

        private static Color4Value[] Copy(Color4Value[] source)
        {
            var copy = Filled();
            for (var i = 0; i < copy.Length && source != null && i < source.Length; i++)
                if (source[i] != null)
                    copy[i] = new Color4Value(source[i].R, source[i].G, source[i].B, source[i].A);
            return copy;
        }

        private static Color4Value[] Filled()
        {
            var matrix = new Color4Value[ValueRules.ThemeCount];
            for (var i = 0; i < matrix.Length; i++) matrix[i] = new Color4Value(1f, 1f, 1f, 1f);
            return matrix;
        }
    }
}
