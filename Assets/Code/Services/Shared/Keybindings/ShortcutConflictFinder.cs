using System.Collections.Generic;

namespace BH.Services.Shared.Keybindings
{
    // A conflict is narrower than a shared key: only within one context, and a Hold never conflicts
    // (consumes nothing). It reports and never repairs - the player decides which shortcut moves.

    /// <summary> Two or more shortcuts that would fire on the same press on the same screen. </summary>
    public readonly struct ShortcutConflict
    {
        public readonly ShortcutBinding Binding;
        public readonly string[] Ids;

        public ShortcutConflict(ShortcutBinding binding, string[] ids)
        {
            Binding = binding;
            Ids = ids;
        }
    }

    /// <summary> Finds shortcuts that would answer to the same press on the same screen. </summary>
    public static class ShortcutConflictFinder
    {
        /// <summary> Every clash in a resolved table, one entry per contested binding. </summary>
        public static List<ShortcutConflict> Find(IReadOnlyDictionary<string, ShortcutBinding[]> resolved)
        {
            var conflicts = new List<ShortcutConflict>();
            if (resolved == null) return conflicts;

            var byBinding = new Dictionary<ShortcutBinding, List<string>>();

            foreach (var (id, bindings) in resolved)
            {
                if (!ShortcutCatalog.TryGet(id, out var entry)) continue;
                if (entry.Kind != ShortcutKind.Press) continue;

                foreach (var binding in bindings)
                {
                    if (!binding.IsBound) continue;

                    if (!byBinding.TryGetValue(binding, out var ids))
                    {
                        ids = new List<string>(2);
                        byBinding[binding] = ids;
                    }
                    if (!ids.Contains(id)) ids.Add(id);
                }
            }

            foreach (var (binding, ids) in byBinding)
            {
                if (ids.Count < 2) continue;

                var contested = Contested(ids);
                if (contested != null) conflicts.Add(new ShortcutConflict(binding, contested));
            }

            return conflicts;
        }

        /// <summary> Just the ids involved in any clash - what a settings row needs to draw itself
        /// as broken. </summary>
        public static HashSet<string> FindConflictingIds(
            IReadOnlyDictionary<string, ShortcutBinding[]> resolved)
        {
            var flagged = new HashSet<string>();
            foreach (var conflict in Find(resolved))
                foreach (var id in conflict.Ids)
                    flagged.Add(id);
            return flagged;
        }

        // Every id that shares a screen with at least one other holder of the same binding. Pairwise
        // rather than "one group per binding", because two shortcuts on disjoint screens holding the
        // same key are not each other's problem even when a third one overlaps both.
        private static string[] Contested(List<string> ids)
        {
            List<string> contested = null;

            for (var i = 0; i < ids.Count; i++)
            {
                if (!ShortcutCatalog.TryGet(ids[i], out var left)) continue;

                for (var j = 0; j < ids.Count; j++)
                {
                    if (i == j) continue;
                    if (!ShortcutCatalog.TryGet(ids[j], out var right)) continue;
                    if ((left.Contexts & right.Contexts) == 0) continue;

                    contested ??= new List<string>(ids.Count);
                    contested.Add(ids[i]);
                    break;
                }
            }

            return contested?.ToArray();
        }
    }
}
