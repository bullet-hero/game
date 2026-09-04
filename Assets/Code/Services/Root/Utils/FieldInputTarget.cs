using System.Globalization;
using BH.Services.Shared.UI;
using UnityEngine.UIElements;

namespace BH.Services.Root.Utils
{
    // ONE FIELD, SEEN AS TEXT, because the input window edits text and nothing else. A FloatField,
    // an IntegerField, a TextField and the editor's two Label-drawn value fields have four different
    // value types and no common base worth reaching for - what they DO share is that every one of
    // them can be read as a string and written from one.
    //
    // Parsing is INVARIANT CULTURE on purpose, in both directions. A level's numbers travel through
    // `level.json` and through this window, and a device set to a comma-decimal locale must not be
    // able to write a value the file cannot hold. The soft keyboard's decimal key is the platform's
    // own, so a comma typed there is accepted on the way in and normalized here.

    /// <summary> One editable field, as the input window sees it: a title, a kind, and text. </summary>
    public interface IFieldInputTarget
    {
        /// <summary> What the window puts above the text - the field's own label, where it has one. </summary>
        string Title { get; }

        /// <summary> Which soft keyboard this field deserves. </summary>
        FieldInputKind Kind { get; }

        /// <summary> True when the field commits on Done alone, false when it follows every keystroke. </summary>
        bool Delayed { get; }

        // A passphrase is the only masked field in the game today, and the window would otherwise
        // show it in clear text on a bar pinned to the top of the screen - which is strictly worse
        // than the in-place editing it replaces. It is its OWN answer rather than a FieldInputKind
        // member because masking is not a keyboard choice: a password takes the ordinary letter
        // keyboard, and folding the two together would make "which layout" and "hide the glyphs"
        // one decision that cannot be made independently.

        /// <summary> Whether the field hides what is typed into it. </summary>
        bool Masked { get; }

        /// <summary> The field's current value, as text. </summary>
        string Read();

        /// <summary> Writes text back into the field. False when the text is not a value at all. </summary>
        bool TryWrite(string text);
    }

    /// <summary> Wraps whichever kind of field the pointer landed on. </summary>
    public static class FieldInputTargets
    {
        /// <summary> The target for this element, or null when it is not an editable field. </summary>
        public static IFieldInputTarget Resolve(VisualElement element)
        {
            for (var e = element; e != null; e = e.parent)
            {
                switch (e)
                {
                    case FloatField field: return new FloatTarget(field);
                    case IntegerField field: return new IntegerTarget(field);
                    case TextField field: return new TextTarget(field);
                }
            }

            return null;
        }

        /// <summary> The target for a value field drawn by something other than a BaseField - the
        /// editor's time and speed labels, which register themselves. </summary>
        public static IFieldInputTarget ForValueField<T>(IValueField<T> field, string title, FieldInputKind kind)
            => new ValueFieldTarget<T>(field, title, kind);

        // A BaseField's `label` is already localized by LocalizedBinder by the time anything can be
        // pressed, so it is taken as it stands rather than resolved a second time.
        private static string TitleOf<T>(BaseField<T> field)
            => string.IsNullOrEmpty(field.label) ? field.name : field.label;

        private sealed class TextTarget : IFieldInputTarget
        {
            private readonly TextField _field;

            public TextTarget(TextField field) => _field = field;

            public string Title => TitleOf(_field);
            public FieldInputKind Kind => FieldInputKind.Text;
            public bool Delayed => _field.textEdition.isDelayed;
            public bool Masked => _field.isPasswordField;

            public string Read() => _field.value ?? string.Empty;

            public bool TryWrite(string text)
            {
                _field.value = text ?? string.Empty;
                return true;
            }
        }

        private sealed class FloatTarget : IFieldInputTarget
        {
            private readonly FloatField _field;

            public FloatTarget(FloatField field) => _field = field;

            public string Title => TitleOf(_field);
            public FieldInputKind Kind => FieldInputKind.Decimal;
            public bool Delayed => _field.textEdition.isDelayed;
            public bool Masked => false;

            public string Read() => _field.value.ToString(CultureInfo.InvariantCulture);

            public bool TryWrite(string text)
            {
                if (!FieldInputNumbers.TryParseFloat(text, out var value)) return false;

                _field.value = value;
                return true;
            }
        }

        private sealed class IntegerTarget : IFieldInputTarget
        {
            private readonly IntegerField _field;

            public IntegerTarget(IntegerField field) => _field = field;

            public string Title => TitleOf(_field);
            public FieldInputKind Kind => FieldInputKind.Integer;
            public bool Delayed => _field.textEdition.isDelayed;
            public bool Masked => false;

            public string Read() => _field.value.ToString(CultureInfo.InvariantCulture);

            public bool TryWrite(string text)
            {
                if (!FieldInputNumbers.TryParseInt(text, out var value)) return false;

                _field.value = value;
                return true;
            }
        }

        // The two editor labels. They are ALWAYS delayed: both mirror something that keeps moving
        // (the playhead, the playback speed), and writing on every keystroke would fight the mirror.
        private sealed class ValueFieldTarget<T> : IFieldInputTarget
        {
            private readonly IValueField<T> _field;

            public ValueFieldTarget(IValueField<T> field, string title, FieldInputKind kind)
            {
                _field = field;
                Title = title;
                Kind = kind;
            }

            public string Title { get; }
            public FieldInputKind Kind { get; }
            public bool Delayed => true;
            public bool Masked => false;

            public string Read() => System.Convert.ToString(_field.value, CultureInfo.InvariantCulture);

            public bool TryWrite(string text)
            {
                if (Kind == FieldInputKind.Integer)
                {
                    if (!FieldInputNumbers.TryParseInt(text, out var whole)) return false;

                    _field.value = (T)System.Convert.ChangeType(whole, typeof(T), CultureInfo.InvariantCulture);
                    return true;
                }

                if (!FieldInputNumbers.TryParseFloat(text, out var value)) return false;

                _field.value = (T)System.Convert.ChangeType(value, typeof(T), CultureInfo.InvariantCulture);
                return true;
            }
        }
    }
}
