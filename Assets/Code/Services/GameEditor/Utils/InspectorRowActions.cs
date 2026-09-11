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
        private const string CaptionClass = "text1";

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

            // A captioned block gets the pair on its CAPTION line instead of beside the whole block.
            // Beside the block the two buttons centre themselves against three lines of field, so
            // they read as belonging to the value rather than to the field - and the caption line,
            // which is one short label on a full-width row, is empty space they could have used.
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
            // A caller whose "row" is really a captioned BLOCK gets the caption treatment instead,
            // resolved here rather than at each call site: several inspectors build a block of a
            // caption above a value view and hand it over as a row, and stacking the pair under the
            // value - which is what appending to a column does - is a layout defect in every one of
            // them. A row that is genuinely a row has no `text1` child and is untouched.
            var caption = ResolveCaption(row);
            if (caption != null) return AttachToCaption(caption, hintKey, onReset, disposables);

            return AppendPair(row, hintKey, onReset, disposables);
        }

        // THE RESOLVE AND THE APPEND ARE TWO METHODS BECAUSE THE CAPTION PATH ENDS UP HERE. The row
        // AttachToCaption builds holds that very caption as its first child, so a builder calling
        // the resolving half back would resolve it again, build another row around it and recurse
        // until the stack ends - which is exactly what a StackOverflowException on opening the
        // inspector was. Every builder in this file appends; only a caller from outside resolves.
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
