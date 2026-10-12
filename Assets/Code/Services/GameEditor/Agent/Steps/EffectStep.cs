using System;
using System.Collections.Generic;
using BH.Core;
using BH.GameEditor.Agent;
using BH.GameEditor.Base;
using BH.GameEditor.Operations.Objects;
using BH.GameEditor.Operations.Resources;
using BH.SDK.Models;
using BH.SDK.Models.Data;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Services;

namespace BH.Services.GameEditor.Agent.Steps
{
    /// <summary> <c>effect</c>: which of the level's effects an effect object plays - a guid or a name from
    /// <c>resources_list effects</c>, <c>none</c>, or <c>new</c>, which mints a default effect in the same
    /// undo step. </summary>
    public sealed class EffectStep : AgentStep
    {
        public AgentObjectRef Target;
        public string Effect;

        /// <summary> The name a minted effect takes; null for the editor's default. </summary>
        public string NewName;

        public const string None = "none";
        public const string New = "new";

        public override string Verb => "effect";

        public override bool TryPrepare(AgentStepContext ctx, Level level, LevelMeta meta, ref LevelState state,
            List<LevelEditorOperation> children, out string error)
        {
            if (!ctx.TryResolveObject(Target, out var id, out var obj, out error)) return false;
            if (obj is not EffectObject)
            {
                error = $"{Target} is not an effect object.";
                return false;
            }

            EffectId effectId;
            if (string.Equals(Effect, None, StringComparison.OrdinalIgnoreCase))
            {
                effectId = EffectId.Null;
            }
            else if (string.Equals(Effect, New, StringComparison.OrdinalIgnoreCase))
            {
                effectId = EffectId.NewGuid();
                var add = ctx.Pool.Get<OpLevelAddEffectResource>();
                add.Init(new EffectData { EffectId = effectId, Name = NewName ?? LevelEffectsService.DefaultName });
                children.Add(add);
                var presets = ctx.GameEffects.Count > 0
                    ? "The game's presets (resources_list effects, marked game) are ready-made; "
                    : string.Empty;
                ctx.Warn($"{Target}: the new effect is the editor's default, a small point burst. {presets}Its " +
                         "settings (shape, colour, rate, lifetime, forces) have no verb of their own: raw_get and " +
                         $"raw_set at level.resources.eff[EffectId={effectId.value}].");
            }
            else if (!TryFind(level, ctx.GameEffects, Effect, out effectId, out error))
            {
                return false;
            }

            var operation = ctx.Pool.Get<OpLevelObjectEffectId>();
            operation.Init(id, effectId);
            children.Add(operation);
            ctx.Touch(id);
            return true;
        }

        /// <summary> An effect of the level or one of the game's presets, by guid, or by its name when exactly
        /// one carries it. </summary>
        public static bool TryFind(Level level, IReadOnlyList<KeyValuePair<EffectId, string>> presets, string text,
            out EffectId effectId, out string error)
        {
            error = null;
            effectId = EffectId.Null;
            var effects = level.Resources.Effects;
            presets ??= Array.Empty<KeyValuePair<EffectId, string>>();

            if (Guid.TryParse(text, out var guid))
            {
                effectId = new EffectId(guid);
                if (effects.ContainsKey(effectId)) return true;
                foreach (var preset in presets)
                    if (preset.Key == effectId)
                        return true;

                error = $"the level has no effect {text}; resources_list effects names them, or give \"new\".";
                return false;
            }

            var matches = 0;
            foreach (var pair in effects)
            {
                if (!string.Equals(pair.Value.Name, text, StringComparison.OrdinalIgnoreCase)) continue;
                effectId = pair.Key;
                matches++;
            }

            foreach (var preset in presets)
            {
                if (!string.Equals(preset.Value, text, StringComparison.OrdinalIgnoreCase)) continue;
                effectId = preset.Key;
                matches++;
            }

            if (matches == 1) return true;

            error = matches == 0
                ? $"the level has no effect named \"{text}\"; resources_list effects names them, or give \"new\"."
                : $"{matches} effects are named \"{text}\"; give the guid from resources_list effects.";
            effectId = EffectId.Null;
            return false;
        }
    }
}
