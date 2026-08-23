using System;
using System.Collections.Generic;
using BH.GameEditor.Composites.Values;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Values;
using BH.Services.GameEditor.Inspector.Contextual;
using BH.Shared.Extensions;
using UniRx;
using UnityEngine.UIElements;
using BH.Shared.Localization;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    // ResourceMeta.ResourceSources is a List<IString>, and every entry is individually localizable -
    // so it gets one row per entry, exactly like the author list, rather than one text field split
    // on newlines. Splitting worked until an author wrote a source containing a line break, or
    // wanted one entry localized: the text field has no way to express either, and silently
    // reinterpreted the data on every commit.

    /// <summary>
    /// Editor for a List&lt;IString&gt; - one SourceItem row per entry plus an Add button, emitting
    /// the whole new list through Changed.
    /// </summary>
    public class SourcesEditorView : IDisposable
    {
        private readonly VisualElement _list;
        private readonly Button _add;
        private readonly VisualTreeAsset _itemTemplate;
        private readonly StringLocalizedEditorView _localizedEditor;

        private readonly List<StringValueView> _rowViews = new();
        private readonly CompositeDisposable _rowDisposables = new(8);
        private readonly CompositeDisposable _disposables = new(2);

        private readonly Subject<List<IString>> _changed = new();
        public IObservable<List<IString>> Changed => _changed;

        private List<IString> _sources = new();

        private readonly ILocalizedText _text;

        public SourcesEditorView(VisualElement list, Button add, VisualTreeAsset itemTemplate,
            StringLocalizedEditorView localizedEditor, ILocalizedText text)
        {
            _text = text;
            _list = list;
            _add = add;
            _itemTemplate = itemTemplate;
            _localizedEditor = localizedEditor;

            _add.SubscribeCallback<ClickEvent>(OnAddClicked).AddTo(_disposables);
        }

        /// <summary> Shows a copy of the given list - the caller's own list is never mutated, every
        /// edit arrives through Changed instead. </summary>
        public void Bind(IReadOnlyList<IString> sources)
        {
            _sources = new List<IString>();
            if (sources != null)
            {
                foreach (var source in sources)
                    _sources.Add(source?.Copy() ?? new StringValue());
            }
            Rebuild();
        }

        private void OnAddClicked(ClickEvent evt)
        {
            _sources.Add(new StringValue());
            Rebuild();
            Emit();
        }

        private void Rebuild()
        {
            ClearRows();

            for (var index = 0; index < _sources.Count; index++)
                _list.Add(CreateRow(index));
        }

        private void ClearRows()
        {
            _rowDisposables.Clear();
            foreach (var view in _rowViews)
                view.Dispose();
            _rowViews.Clear();
            _list.Clear();
        }

        private VisualElement CreateRow(int index)
        {
            var row = _itemTemplate.Instantiate();

            var valueView = new StringValueView(row.Q<VisualElement>("source-value"), _text);
            _rowViews.Add(valueView);
            valueView.Bind(_sources[index]);

            valueView.ValueChanged.Subscribe(value => OnValueChanged(index, value)).AddTo(_rowDisposables);
            valueView.EditLocalizedRequested
                .Subscribe(_ => _localizedEditor.Open(_sources[index], value => OnValueChanged(index, value)))
                .AddTo(_rowDisposables);
            row.Q<Button>("source-remove").SubscribeCallback<ClickEvent>(_ => OnRemoveClicked(index))
                .AddTo(_rowDisposables);

            return row;
        }

        private void OnValueChanged(int index, IString value)
        {
            if (index < 0 || index >= _sources.Count) return;
            _sources[index] = value?.Copy() ?? new StringValue();
            Emit();
        }
        private void OnRemoveClicked(int index)
        {
            if (index < 0 || index >= _sources.Count) return;
            _sources.RemoveAt(index);
            Rebuild();
            Emit();
        }

        private void Emit()
        {
            var copy = new List<IString>(_sources.Count);
            foreach (var source in _sources)
                copy.Add(source.Copy());
            _changed.OnNext(copy);
        }

        public void Dispose()
        {
            ClearRows();
            _rowDisposables.Dispose();
            _disposables.Dispose();
            _changed.Dispose();
        }
    }
}
