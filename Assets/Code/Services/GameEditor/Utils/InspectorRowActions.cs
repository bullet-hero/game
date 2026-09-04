using System;
using System.Collections.Generic;
using BH.Services.Shared.Elements;
using BH.Shared.Extensions;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Utils
{
    // The trailing pair every inspector field row in this project ends with - a `?` that explains
    // the field and a `⟲` that puts it back to what the SDK ships - plus the one placement trick
    // the pair needs at the top of a Foldout.
    //
    // It lives here rather than inside one inspector because two of them want the identical thing
    // and their rows are built in opposite ways: the audio inspector builds every row from scratch
    // (Wrap), while the effect inspector already has rows of its own and only needs the two buttons
    // appended (AttachTo). Both must produce the SAME row shape, or the two icon columns line up in
    // one panel and step in the other, which reads as a rendering defect rather than as two
    // authors.
    //
    // The class names are written out here and nowhere else. `Style.uss` owns what they look like
    // (`.hint-btn--field`, `.btn-icon1 .btn-icon--reset .btn-icon--field`); this owns which
    // elements wear them.

    /// <summary> The `?` + reset pair an inspector field row ends with, and the Foldout header
    /// placement that pair needs. </summary>
    public static class InspectorRowActions
    {
        private const string HintClass = "hint-btn--field";
        private const string ResetClass = "btn-icon--reset";
        private const string IconClass = "btn-icon1";
        private const string IconFieldClass = "btn-icon--field";
        private const string BlockClass = "inspector-fields";

        /// <summary>
        /// Builds a row around <paramref name="control"/>, ends it with the pair, and adds it to
        /// <paramref name="parent"/>. For a caller whose control is not in a row yet.
        /// </summary>
        public static VisualElement Wrap(VisualElement control, VisualElement parent, string hintKey,
            Action onReset, ICollection<IDisposable> disposables)
        {
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, flexGrow = 1 } };

            // The control keeps whatever wrapper it arrived in rather than being reparented into the
            // row bare: a template may author `width: 100%` inline, and a percentage resolves
            // against the PARENT - in a row that also holds two buttons it would size itself off the
            // whole row and only fit by shrinking.
            control.style.flexGrow = 1;
            control.style.minWidth = 0;
            row.Add(control);

            AttachTo(row, hintKey, onReset, disposables);
            parent.Add(row);
            return row;
        }

        // The third shape, and the one an inspector whose fields are AUTHORED needs: the control is
        // already sitting in the panel at the right place, so the row has to be inserted where it
        // stands rather than appended. What gets wrapped is the field's BLOCK - the `.inspector-fields`
        // element, which is the control itself in one markup style (`class="toggle1 inspector-fields"`)
        // and an ancestor holding a Label above the control in the other. Wrapping the inner control
        // in the second case would put the pair beside the value and under the caption, which reads as
        // belonging to the value rather than to the field.
        //
        // The class travels WITH the block onto the row, so the panel's own gutter stays one gutter:
        // left where it was, a row nested inside it would add a second.

        /// <summary> Wraps an already-placed field in a row ending with the pair, at the position it
        /// already occupies. Returns null when the control is not in a hierarchy. </summary>
        public static VisualElement WrapField(VisualElement control, string hintKey, Action onReset,
            ICollection<IDisposable> disposables)
        {
            var block = ResolveBlock(control);
            var parent = block?.hierarchy.parent;
            if (parent == null) return null;

            var index = parent.hierarchy.IndexOf(block);
            block.RemoveFromHierarchy();

            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, flexGrow = 1 } };
            if (block.ClassListContains(BlockClass))
            {
                block.RemoveFromClassList(BlockClass);
                row.AddToClassList(BlockClass);
            }

            block.style.flexGrow = 1;
            block.style.minWidth = 0;
            row.Add(block);

            AttachTo(row, hintKey, onReset, disposables);
            parent.hierarchy.Insert(index, row);
            return row;
        }

        private static VisualElement ResolveBlock(VisualElement control)
        {
            for (var element = control; element != null; element = element.hierarchy.parent)
                if (element.ClassListContains(BlockClass))
                    return element;
            return control;
        }

        // The `?` is handed back rather than only added, for the rows whose MEANING moves under
        // them: a polymorphic group reuses one slot for several fields (Scale's shows the scale, or
        // a speed range), and the hint has to follow the label. Nothing else needs the reference.

        /// <summary>
        /// Appends the pair to a row that already exists. For a caller that builds its own rows.
        /// Returns the `?`, whose key a caller may repoint later.
        /// </summary>
        public static HintTooltipButton AttachTo(VisualElement row, string hintKey, Action onReset,
            ICollection<IDisposable> disposables)
        {
            var hint = new HintTooltipButton { HintKey = hintKey };
            hint.AddToClassList(HintClass);
            row.Add(hint);

            if (onReset == null)
            {
                AttachSpacer(row);
                return hint;
            }

            var reset = new Button();
            reset.AddToClassList(IconClass);
            reset.AddToClassList(ResetClass);
            reset.AddToClassList(IconFieldClass);
            row.Add(reset);

            var subscription = reset.SubscribeCallback<ClickEvent>(_ => onReset());
            disposables?.Add(subscription);
            return hint;
        }

        // A row with nothing of its own to reset still holds the column open. Dropping the button
        // instead would step the `?` right on that one row, and one row out of line reads as a
        // layout bug rather than as an absence.

        /// <summary> Holds the reset column open on a row that has nothing to reset. </summary>
        public static void AttachSpacer(VisualElement row)
        {
            var spacer = new VisualElement();
            spacer.AddToClassList(IconFieldClass);
            row.Add(spacer);
        }

        // A `<ui:Foldout>`'s uxml children land in its CONTENT, so a header row cannot be authored
        // where it belongs, and a button placed INSIDE the header Toggle is fired by that Toggle's
        // own click handling - it would fold the group instead of opening the hint
        // (`HintTooltipButton`'s header states the rule). So the row is authored in the content and
        // reparented onto the Foldout ITSELF, where `.foldout-actions` lays it over the right end of
        // the 54px header band.
        //
        // The markup keeps the key, which is what matters: a WINDOW hint's `_header`/`_body` pair is
        // collected by a scan of the uxml, and a key assigned in code would be invisible to it.
        // Reparenting rather than building the row here also keeps both buttons reachable while the
        // group is COLLAPSED - they become siblings of the content instead of part of it.

        /// <summary> Moves a group's authored `?`+reset row out of a Foldout's content and onto the
        /// Foldout itself, where it overlays the header. Returns null when the row is absent. </summary>
        public static VisualElement MoveActionsIntoHeader(Foldout foldout, string actionsName)
        {
            var actions = foldout?.Q<VisualElement>(actionsName);
            if (actions == null) return null;

            actions.RemoveFromHierarchy();
            foldout.hierarchy.Add(actions);
            return actions;
        }
    }
}
