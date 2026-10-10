using System;
using System.Collections.Generic;
using BH.GameEditor.Composites.Values;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Meta;
using BH.SDK.Models.Values;
using BH.Services.GameEditor.Inspector.Contextual;
using BH.Shared.Extensions;
using UniRx;
using UnityEngine.UIElements;
using BH.Shared.Localization;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    /// <summary>
    /// Editor for a List&lt;Author&gt;: a row per author, an Add button, one Changed event with the whole
    /// list. A plain helper queried off any root (level or resource authors), not a registered View.
    /// </summary>
    public class AuthorsEditorView : IDisposable
    {
        private readonly VisualElement _list;
        private readonly Button _add;
        private readonly VisualTreeAsset _itemTemplate;
        private readonly StringLocalizedEditorView _localizedEditor;

        private readonly List<StringValueView> _rowViews = new();
        private readonly CompositeDisposable _rowDisposables = new(8);
        private readonly CompositeDisposable _disposables = new(2);

        private readonly Subject<List<Author>> _changed = new();
        public IObservable<List<Author>> Changed => _changed;

        private List<Author> _authors = new();

        private readonly ILocalizedText _text;

        public AuthorsEditorView(VisualElement list, Button add, VisualTreeAsset itemTemplate,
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
        public void Bind(IReadOnlyList<Author> authors)
        {
            _authors = new List<Author>();
            if (authors != null)
            {
                foreach (var author in authors)
                    _authors.Add(author?.Copy() ?? new Author());
            }
            Rebuild();
        }

        private void OnAddClicked(ClickEvent evt)
        {
            _authors.Add(new Author());
            Rebuild();
            Emit();
        }

        // Full rebuild on every structural change rather than a diff: the list is bounded by
        // ResourceRules.MaxAuthors and only ever changes on an explicit add/remove click, so
        // there is nothing here a diff would buy.
        private void Rebuild()
        {
            ClearRows();

            for (var index = 0; index < _authors.Count; index++)
                _list.Add(CreateRow(index));
        }

        private void ClearRows()
        {
            ReleaseRows();
            _list.Clear();
        }

        private void ReleaseRows()
        {
            _rowDisposables.Clear();
            foreach (var view in _rowViews)
                view.Dispose();
            _rowViews.Clear();
        }

        private VisualElement CreateRow(int index)
        {
            var row = _itemTemplate.Instantiate();
            var author = _authors[index];

            var url = row.Q<TextField>("author-url");
            url.isDelayed = true;
            url.SetValueWithoutNotify(author.Url);

            var nameView = new StringValueView(row.Q<VisualElement>("author-name"), _text);
            _rowViews.Add(nameView);
            nameView.Bind(author.Name);

            var creditView = new StringValueView(row.Q<VisualElement>("author-credit"), _text);
            _rowViews.Add(creditView);
            creditView.Bind(author.Credit);

            nameView.ValueChanged.Subscribe(value => OnNameChanged(index, value)).AddTo(_rowDisposables);
            nameView.EditLocalizedRequested
                .Subscribe(_ => _localizedEditor.Open(_authors[index].Name, value => OnNameChanged(index, value)))
                .AddTo(_rowDisposables);
            creditView.ValueChanged.Subscribe(value => OnCreditChanged(index, value)).AddTo(_rowDisposables);
            creditView.EditLocalizedRequested
                .Subscribe(_ => _localizedEditor.Open(_authors[index].Credit, value => OnCreditChanged(index, value)))
                .AddTo(_rowDisposables);
            url.SubscribeCallbackValue(_ => OnUrlChanged(index, url.value)).AddTo(_rowDisposables);
            row.Q<Button>("author-remove").SubscribeCallback<ClickEvent>(_ => OnRemoveClicked(index))
                .AddTo(_rowDisposables);

            return row;
        }

        private void OnNameChanged(int index, IString value)
        {
            if (index < 0 || index >= _authors.Count) return;
            _authors[index] = new Author(value?.Copy() ?? new StringValue(),
                _authors[index].Url, _authors[index].Credit.Copy());
            Emit();
        }
        private void OnCreditChanged(int index, IString value)
        {
            if (index < 0 || index >= _authors.Count) return;
            _authors[index] = new Author(_authors[index].Name.Copy(),
                _authors[index].Url, value?.Copy() ?? new StringValue());
            Emit();
        }
        private void OnUrlChanged(int index, string url)
        {
            if (index < 0 || index >= _authors.Count) return;
            _authors[index] = new Author(_authors[index].Name.Copy(),
                url ?? string.Empty, _authors[index].Credit.Copy());
            Emit();
        }
        private void OnRemoveClicked(int index)
        {
            if (index < 0 || index >= _authors.Count) return;
            _authors.RemoveAt(index);
            Rebuild();
            Emit();
        }

        private void Emit()
        {
            var copy = new List<Author>(_authors.Count);
            foreach (var author in _authors)
                copy.Add(author.Copy());
            _changed.OnNext(copy);
        }

        // Teardown touches only subscriptions, never the tree: a PanelRenderer may release its elements
        // before the container is disposed (Play-mode exit), and a hierarchy write then throws and aborts
        // VContainer's whole dispose chain.

        public void Dispose()
        {
            ReleaseRows();
            _rowDisposables.Dispose();
            _disposables.Dispose();
            _changed.Dispose();
        }
    }
}
