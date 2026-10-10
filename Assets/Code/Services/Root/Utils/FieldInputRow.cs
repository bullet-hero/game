using System.Collections.Generic;
using UnityEngine.UIElements;

namespace BH.Services.Root.Utils
{
    // The input bar's arrows walk a ROW, discovered and not declared: the pressed field's nearest ancestor
    // holding more than one field, at most two levels up (an X/Y/Z container, never a whole inspector).
    // Declaring siblings would touch forty call sites and go stale; the visual tree already knows.

    /// <summary> Collects the fields that belong to the same row as the one that was pressed. </summary>
    public static class FieldInputRow
    {
        /// <summary> How far up the tree a row may be looked for. </summary>
        private const int MaxAncestors = 2;

        /// <summary> The most fields one row may hold, so a mis-shaped hierarchy cannot turn a whole
        /// panel into a row the arrows walk forever. </summary>
        private const int MaxFields = 8;

        /// <summary>
        /// The row <paramref name="element"/> sits in, and its own index within it. A single field
        /// answers as a row of one; an element that is not a field at all answers as an empty row.
        /// </summary>
        public static IReadOnlyList<IFieldInputTarget> Collect(VisualElement element, out int index)
        {
            index = 0;

            var field = FindField(element);
            if (field == null || !IsEditable(field)) return System.Array.Empty<IFieldInputTarget>();

            var container = field.parent;
            var fields = new List<VisualElement>();

            for (var level = 0; level < MaxAncestors && container != null; level++)
            {
                fields.Clear();
                CollectFields(container, fields);

                if (fields.Count > 1) break;

                container = container.parent;
            }

            if (fields.Count <= 1)
            {
                var single = FieldInputTargets.Resolve(field);
                return single == null
                    ? System.Array.Empty<IFieldInputTarget>()
                    : new[] { single };
            }

            var targets = new List<IFieldInputTarget>(fields.Count);

            foreach (var candidate in fields)
            {
                var target = FieldInputTargets.Resolve(candidate);
                if (target == null) continue;

                if (candidate == field) index = targets.Count;
                targets.Add(target);
            }

            return targets;
        }

        /// <summary> The nearest editable field at or above this element. </summary>
        public static VisualElement FindField(VisualElement element)
        {
            for (var e = element; e != null; e = e.parent)
                if (IsField(e))
                    return e;

            return null;
        }

        private static bool IsField(VisualElement element)
            => element is FloatField or IntegerField or TextField;

        // A disabled or read-only field is still FOUND - a press on one must stop here rather than fall
        // through to whatever is under it - but it is never edited: the window used to open on it and
        // write straight past the SetEnabled(false) that was the whole point of greying it.

        /// <summary> Whether a field may be typed into right now: enabled, and not read-only. </summary>
        public static bool IsEditable(VisualElement field)
        {
            if (field == null || !field.enabledInHierarchy) return false;

            return field switch
            {
                FloatField f => !f.isReadOnly,
                IntegerField i => !i.isReadOnly,
                TextField t => !t.isReadOnly,
                _ => false,
            };
        }

        // Depth-first and in tree order, which is what makes the arrows walk X, then Y, then Z. It
        // does not descend INTO a field - a TextField's own text input is a child of it.
        private static void CollectFields(VisualElement container, List<VisualElement> fields)
        {
            for (var i = 0; i < container.childCount; i++)
            {
                if (fields.Count >= MaxFields) return;

                var child = container[i];

                if (IsField(child))
                {
                    // Skipped, not collected: the arrows must not walk into a field the press itself
                    // could not have opened.
                    if (IsEditable(child)) fields.Add(child);
                    continue;
                }

                CollectFields(child, fields);
            }
        }
    }
}
