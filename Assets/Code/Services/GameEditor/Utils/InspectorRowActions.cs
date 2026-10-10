using System;
using System.Collections.Generic;
using BH.Services.Shared.Elements;
using BH.Shared.Extensions;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Utils
{
    // The trailing pair of every inspector field row (a `?` hint, a reset to the SDK default) plus the
    // placement trick at the top of a Foldout. Two inspectors build rows in opposite ways (Wrap, AttachTo)
    // and must produce the SAME shape. Style.uss owns the look; this owns which elements wear which class.

    /// <summary> The `?` + reset pair an inspector field row ends with, and the Foldout header
    /// placement that pair needs. </summary>
    public static class InspectorRowActions
    {
        private const string HintClass = "hint-btn--field";
        private const string ResetClass = "btn-icon--reset";
        private const string IconClass = "btn-icon1";
        private const string IconFieldClass = "btn-icon--field";
        private const string BlockClass = "inspector-fields";
        private const string CaptionClass = "text1";

        /// <summary>
        /// Builds a row around <paramref name="control"/>, ends it with the pair, and adds it to
        /// <paramref name="parent"/>. For a caller whose control is not in a row yet.
        /// </summary>
        public static VisualElement Wrap(VisualElement control, VisualElement parent, string hintKey,
            Action onReset, ICollection<IDisposable> disposables)
        {
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, flexGrow = 1 } };

            // The control keeps its wrapper: a template may author `width: 100%` inline and a percentage
            // resolves against the PARENT, so reparented bare it would size off the whole row.
            control.style.flexGrow = 1;
            control.style.minWidth = 0;
            row.Add(control);

            AttachTo(row, hintKey, onReset, disposables);
            parent.Add(row);
            return row;
        }

        // The third shape, for AUTHORED inspectors: the row is inserted where the control stands. What is
        // wrapped is the field's BLOCK (`.inspector-fields`: the control itself, or its ancestor holding the
        // caption). The class travels WITH the block onto the row so the panel's gutter stays one gutter.

        /// <summary> Wraps an already-placed field in a row ending with the pair, at the position it
        /// already occupies. Returns null when the control is not in a hierarchy. </summary>
        public static VisualElement WrapField(VisualElement control, string hintKey, Action onReset,
            ICollection<IDisposable> disposables)
        {
            var block = ResolveBlock(control);

            // A captioned block gets the pair on its CAPTION line: beside the block the buttons centre
            // against three lines of field and read as belonging to the value, and the caption row is empty
            // space.
            var caption = ResolveCaption(block);
            if (caption != null) return WrapCaption(caption, hintKey, onReset, disposables);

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

        // A DIRECT child only. A caption deeper in belongs to something nested inside the field (a
        // value view's own "Type" row carries one), and hanging the field's pair off that would put
        // it on a line describing a different thing.
        private static VisualElement ResolveCaption(VisualElement block)
        {
            if (block == null) return null;

            for (var i = 0; i < block.hierarchy.childCount; i++)
            {
                var child = block.hierarchy[i];
                if (child is Label && child.ClassListContains(CaptionClass)) return child;
            }

            return null;
        }

        // The caption is the field's own name, so a pair sitting at the end of its line reads as
        // belonging to the field - which is what the two buttons mean - and costs no row of its own:
        // that line was one short label and a full width of nothing.

        /// <summary> Puts the pair at the right end of a field's CAPTION line, in place. Returns the
        /// `?`, whose key a caller may repoint later; null when the caption is not in a hierarchy. </summary>
        public static HintTooltipButton AttachToCaption(VisualElement caption, string hintKey,
            Action onReset, ICollection<IDisposable> disposables)
        {
            var parent = caption?.hierarchy.parent;
            if (parent == null) return null;

            var index = parent.hierarchy.IndexOf(caption);
            caption.RemoveFromHierarchy();

            var row = BuildCaptionRow(caption);
            var hint = AppendPair(row, hintKey, onReset, disposables);
            parent.hierarchy.Insert(index, row);
            return hint;
        }

        private static VisualElement WrapCaption(VisualElement caption, string hintKey, Action onReset,
            ICollection<IDisposable> disposables)
        {
            var parent = caption.hierarchy.parent;
            var index = parent.hierarchy.IndexOf(caption);
            caption.RemoveFromHierarchy();

            var row = BuildCaptionRow(caption);
            AppendPair(row, hintKey, onReset, disposables);
            parent.hierarchy.Insert(index, row);
            return row;
        }

        private static VisualElement BuildCaptionRow(VisualElement caption)
        {
            var row = new VisualElement
            {
                style = { flexDirection = FlexDirection.Row, alignItems = Align.Center },
            };

            caption.style.flexGrow = 1;
            caption.style.minWidth = 0;
            row.Add(caption);
            return row;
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
            // A caller whose "row" is a captioned BLOCK gets the caption treatment, resolved here not at each
            // call site (appending would stack the pair under the value). A real row has no `text1` child and
            // is untouched.
            var caption = ResolveCaption(row);
            if (caption != null) return AttachToCaption(caption, hintKey, onReset, disposables);

            return AppendPair(row, hintKey, onReset, disposables);
        }

        // The resolve and the append are two methods because the caption path ends up here: a builder calling
        // the resolving half back would resolve again and recurse to a StackOverflowException. Builders
        // append only.
        private static HintTooltipButton AppendPair(VisualElement row, string hintKey, Action onReset,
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

        // A `<ui:Foldout>`'s uxml children land in its CONTENT, and a button INSIDE the header Toggle would
        // fold the group (HintTooltipButton): so the row is authored in the content and reparented onto the
        // Foldout (`.foldout-actions`). The markup keeps the hint key; a uxml scan collects it.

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
