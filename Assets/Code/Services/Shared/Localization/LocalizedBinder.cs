using System;
using System.Collections.Generic;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.Shared.Localization
{
    // What UXML gets for free and code does not. A `<Bindings><LocalizedString/>` in markup follows
    // the language on its own; an element BUILT in C# has nobody to re-resolve it, so before this
    // every such label froze in whichever language happened to be active when it was created.
    //
    // One binder per application with one subscription, rather than a LocalizedString object per
    // element with a StringChanged subscription each: the screens here build elements in the
    // hundreds, and the package's own path cannot report a missing key (see ILocalizedText) - it
    // would quietly paint "No translation found for '...'" into a label instead.
    //
    // A binding holds its element WEAKLY and applies through a delegate that TAKES the element
    // rather than capturing it, which is the only reason that works: a captured element would keep
    // the whole visual tree of a closed screen alive for as long as the binder lives. Dead entries
    // are pruned on the next apply, so a screen that goes away needs to unbind nothing - Unbind
    // exists for the case where an element outlives its key, not for teardown.

    /// <summary> Keeps text that was set from C# following the language. </summary>
    public class LocalizedBinder : IDisposable
    {
        private static readonly Action<VisualElement, string> ApplyText = static (element, text) =>
        {
            switch (element)
            {
                // Foldout is not a TextElement: its own `text` writes through to the toggle inside
                // it, and reaching for that toggle from outside would depend on Foldout's internals.
                case Foldout foldout: foldout.text = text; break;
                case TextElement textElement: textElement.text = text; break;
            }
        };

        private static readonly Action<VisualElement, string> ApplyTooltip =
            static (element, text) => element.tooltip = text;

        private readonly ILocalizedText _text;
        private readonly List<Binding> _bindings = new();
        private readonly IDisposable _subscription;

        public LocalizedBinder(ILocalizedText text)
        {
            _text = text;
            _subscription = text.LanguageChanged.Subscribe(_ => Refresh());
        }

        /// <summary> Binds an element's own text - a Label, a Button, a Foldout. </summary>
        public void BindText(VisualElement element, string key, Func<object[]> args = null)
            => Bind(element, key, ApplyText, args);

        /// <summary> Binds a field's label, the text beside the control rather than inside it. </summary>
        public void BindLabel<TValue>(BaseField<TValue> field, string key, Func<object[]> args = null)
            => Bind(field, key, LabelSetter<TValue>.Apply, args);

        /// <summary> Binds an element's tooltip. </summary>
        public void BindTooltip(VisualElement element, string key, Func<object[]> args = null)
            => Bind(element, key, ApplyTooltip, args);

        // The general form, and the one a caller reaches for when the text lands somewhere none of
        // the three above cover - a placeholder, a header on a custom element, a value formatted
        // into something bigger. The delegate must not capture the element: see the type header.

        /// <summary> Binds <paramref name="key"/> to whatever <paramref name="apply"/> does with it,
        /// for as long as <paramref name="owner"/> is alive. </summary>
        public void Bind(VisualElement owner, string key, Action<VisualElement, string> apply,
            Func<object[]> args = null)
        {
            if (owner == null || string.IsNullOrEmpty(key) || apply == null) return;

            var binding = new Binding(owner, key, apply, args);
            _bindings.Add(binding);
            Apply(binding);
        }

        /// <summary> Drops every binding on <paramref name="element"/>, leaving its current text in
        /// place. For an element whose key changes, not for teardown. </summary>
        public void Unbind(VisualElement element)
        {
            if (element == null) return;

            for (var i = _bindings.Count - 1; i >= 0; i--)
            {
                if (!_bindings[i].Owner.TryGetTarget(out var owner) || owner == element)
                    _bindings.RemoveAt(i);
            }
        }

        /// <summary> Re-resolves every live binding. Called on a language change; public because a
        /// caller whose Smart Format arguments changed needs the same sweep. </summary>
        public void Refresh()
        {
            for (var i = _bindings.Count - 1; i >= 0; i--)
            {
                if (!Apply(_bindings[i])) _bindings.RemoveAt(i);
            }
        }

        public void Dispose()
        {
            _subscription?.Dispose();
            _bindings.Clear();
        }

        /// <summary> False when the element is gone and the binding should be dropped. </summary>
        private bool Apply(Binding binding)
        {
            if (!binding.Owner.TryGetTarget(out var owner)) return false;

            var args = binding.Args?.Invoke();
            var text = args == null ? _text.Get(binding.Key) : _text.Get(binding.Key, args);
            binding.Apply(owner, text);
            return true;
        }

        // BaseField<T>.label is reachable only through the closed generic, so the setter is cached
        // per T rather than rebuilt per call - one delegate per field type in the whole session.
        private static class LabelSetter<TValue>
        {
            public static readonly Action<VisualElement, string> Apply =
                static (element, text) => ((BaseField<TValue>)element).label = text;
        }

        private readonly struct Binding
        {
            public readonly WeakReference<VisualElement> Owner;
            public readonly string Key;
            public readonly Action<VisualElement, string> Apply;
            public readonly Func<object[]> Args;

            public Binding(VisualElement owner, string key, Action<VisualElement, string> apply,
                Func<object[]> args)
            {
                Owner = new WeakReference<VisualElement>(owner);
                Key = key;
                Apply = apply;
                Args = args;
            }
        }
    }
}
