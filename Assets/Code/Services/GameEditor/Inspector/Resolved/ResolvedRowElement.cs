using System;
using System.Text;
using BH.GameEditor.Composites.Fields;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Utils;
using UniRx;
using Unity.Mathematics;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Inspector.Resolved
{
    // One Resolved row: caption, value, keyframe indicator with neighbour arrows. Hand-built, not a .uxml
    // clone (rows depend on ObjectType). The Label is written only when the formatted TEXT changed (layout
    // and text shaping per row per frame); the StringBuilder is per row.

    /// <summary> One row of the inspector's Resolved readout. </summary>
    public sealed class ResolvedRowElement : IDisposable
    {
        private const string KeyClassPrefix = "resolved-key--";

        private readonly Label _caption;
        private readonly Label _value;
        private readonly Button _key;
        private readonly Button _prev;
        private readonly Button _next;

        private readonly StringBuilder _builder = new(64);
        private readonly Subject<Unit> _keyClicked = new();
        private readonly Subject<Unit> _prevClicked = new();
        private readonly Subject<Unit> _nextClicked = new();

        private ResolvedRowState _writtenState = (ResolvedRowState)byte.MaxValue;

        public ResolvedField Field { get; }
        public VisualElement Root { get; }

        public IObservable<Unit> KeyClicked => _keyClicked;
        public IObservable<Unit> PrevClicked => _prevClicked;
        public IObservable<Unit> NextClicked => _nextClicked;

        /// <summary> <paramref name="separator"/> opens a group: the row draws a rule above itself.
        /// The composed block needs one - without it the summed layer reads as one more track. </summary>
        public ResolvedRowElement(in ResolvedField field, string caption, bool separator)
        {
            Field = field;

            Root = new VisualElement();
            Root.AddToClassList("resolved-row");
            Root.AddToClassList("inspector-fields");
            if (separator) Root.AddToClassList("resolved-row--group");

            _caption = new Label(caption);
            _caption.AddToClassList("text2");
            _caption.AddToClassList("resolved-caption");
            Root.Add(_caption);

            _value = new Label(string.Empty);
            _value.AddToClassList("text1");
            _value.AddToClassList("runtime-text");
            _value.AddToClassList("resolved-value");
            Root.Add(_value);

            // A composed or inherited value has no track, so it gets no indicator and no arrows at
            // all rather than three disabled controls saying the same thing three times.
            if (!field.Keyable) return;

            _prev = MakeButton("<", () => _prevClicked.OnNext(Unit.Default));
            _key = MakeIndicator();
            _next = MakeButton(">", () => _nextClicked.OnNext(Unit.Default));

            Root.Add(_prev);
            Root.Add(_key);
            Root.Add(_next);
        }

        /// <summary> Writes one frame's answer. </summary>
        public void Write(in float4x4 value, ValueMixedMask mixed, ResolvedRowState state,
            float angleFactor, string angleSuffix, bool hasPrev, bool hasNext)
        {
            _builder.Clear();
            ResolvedValueFormat.Append(_builder, Field.Kind, value, mixed, angleFactor, angleSuffix);
            WriteIfChanged(_value, _builder);

            WriteState(state, hasPrev, hasNext);
        }

        /// <summary> Nothing resolved this frame - the object is not in the simulation at all. </summary>
        public void WriteUnavailable(ResolvedRowState state, bool hasPrev, bool hasNext)
        {
            _builder.Clear();
            _builder.Append(MixedValueUI.Dash);
            WriteIfChanged(_value, _builder);

            WriteState(state, hasPrev, hasNext);
        }

        private void WriteState(ResolvedRowState state, bool hasPrev, bool hasNext)
        {
            if (_key == null) return;

            if (_writtenState != state)
            {
                if (_writtenState != (ResolvedRowState)byte.MaxValue)
                    _key.RemoveFromClassList(ClassOf(_writtenState));
                _key.AddToClassList(ClassOf(state));
                _writtenState = state;
            }

            _key.SetEnabled(state is ResolvedRowState.Key or ResolvedRowState.Mixed);
            _prev.SetEnabled(hasPrev);
            _next.SetEnabled(hasNext);
        }

        private static string ClassOf(ResolvedRowState state) => state switch
        {
            ResolvedRowState.Key => KeyClassPrefix + "key",
            ResolvedRowState.Tween => KeyClassPrefix + "tween",
            ResolvedRowState.Hold => KeyClassPrefix + "hold",
            ResolvedRowState.Mixed => KeyClassPrefix + "mixed",
            _ => KeyClassPrefix + "default",
        };

        /// <summary> Sets the caption after a language change - the row itself outlives one. </summary>
        public void SetCaption(string caption)
        {
            if (_caption.text != caption) _caption.text = caption;
        }

        public void SetTooltips(string keyTooltip, string prevTooltip, string nextTooltip)
        {
            if (_key == null) return;
            _key.tooltip = keyTooltip;
            _prev.tooltip = prevTooltip;
            _next.tooltip = nextTooltip;
        }

        private Button MakeIndicator()
        {
            var button = new Button(() => _keyClicked.OnNext(Unit.Default));
            button.AddToClassList("resolved-key");
            button.AddToClassList(ClassOf(ResolvedRowState.Default));
            _writtenState = ResolvedRowState.Default;
            return button;
        }

        private static Button MakeButton(string text, Action onClick)
        {
            var button = new Button(onClick) { text = text };
            button.AddToClassList("btn1");
            button.AddToClassList("resolved-arrow");
            return button;
        }

        // Comparing against what the Label already holds, without materializing the builder - see
        // this file's header for why the whole row is shaped around avoiding that string.
        private static void WriteIfChanged(Label label, StringBuilder builder)
        {
            var current = label.text;
            if (current != null && current.Length == builder.Length)
            {
                var same = true;
                for (var i = 0; i < builder.Length && same; i++)
                    same = current[i] == builder[i];
                if (same) return;
            }

            label.text = builder.ToString();
        }

        public void Dispose()
        {
            _keyClicked.Dispose();
            _prevClicked.Dispose();
            _nextClicked.Dispose();
        }
    }
}
