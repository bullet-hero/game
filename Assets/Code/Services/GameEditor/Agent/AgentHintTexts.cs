using System.Collections.Generic;
using BH.SDK.Agent;
using BH.SDK.Agent.Messages;

namespace BH.Services.GameEditor.Agent
{
    /// <summary> The sentence behind each <see cref="AgentHintKey"/>. The server decides when to repeat one;
    /// this only words it. </summary>
    public static class AgentHintTexts
    {
        private static readonly Dictionary<string, string> Texts = new()
        {
            [AgentHintKey.ZeroSizeGroup] =
                "An object with no size keyframe has no extent and draws nothing. Add a size key to make it visible.",
            [AgentHintKey.SpanOutsideParent] =
                "A child whose span reaches outside its parent's only plays inside the parent's. That is legal.",
            [AgentHintKey.SameLayerSameStartRandom] =
                "Objects sharing an effective layer and a start frame roll identical random values. Change one.",
            [AgentHintKey.LocalKeyframes] =
                "You give keyframe frames as global frames; the file stores them relative to the object's span.",
            [AgentHintKey.EffectiveLayer] =
                "A layer is the effective one: your value is the sum up the parent chain, not the file's number.",
            [AgentHintKey.StaleRead] =
                "The level changed since your last read. Read again, then resend the batch with the new revision.",
            [AgentHintKey.PrefabMode] =
                "The editor is in Prefab Mode: object ids belong to the template, and level-wide calls need prefab_mode_exit.",
            [AgentHintKey.ContextMissing] =
                "The level has no context file yet. Create ai/CONTEXT.md with context_write once you learn something a later session needs; guide topic \"context\" shows its sections.",
            [AgentHintKey.ThemeUnset] =
                "A {\"theme\": n} colour reads the theme the level's timeline sets, and this level sets none, so the slots read the game's default palette. Set one with levelkey game theme; resources_list themes lists the game's ready-made ones.",
            [AgentHintKey.SameLayerOrder] =
                "Two objects never share an effective layer while both play: a batch lifts the later one to the next free layer and says so. Give each object its own layer, the one on top the higher.",
            [AgentHintKey.ContextNotUndoable] =
                "context_write saves straight to the level folder: it is no history step, and Undo does not revert it.",
        };

        public static string Of(string key) => Texts.TryGetValue(key, out var text) ? text : key;

        public static List<AgentHint> Build(IEnumerable<string> keys)
        {
            var hints = new List<AgentHint>();
            foreach (var key in keys) hints.Add(new AgentHint { Key = key, Text = Of(key) });
            return hints;
        }
    }
}
