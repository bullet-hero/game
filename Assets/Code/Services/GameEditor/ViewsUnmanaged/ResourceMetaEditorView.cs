using System;
using BH.GameEditor.Composites.Values;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Meta;
using BH.SDK.Models.Primitives.Resources;
using BH.Services.GameEditor.Inspector.Contextual;
using BH.Services.GameEditor.Settings;
using BH.Services.Shared;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    /// <summary>
    /// Modal editor for one ResourceMeta record - the UGC attribution of a single user-defined
    /// resource. Follows the Inspector/Contextual Open(current, onCommitted) shape, except that it
    /// commits on Apply rather than on every field: a record is a set of fields that only makes
    /// sense together, and one undo step per keystroke across nine fields would bury the rest of
    /// the undo history.
    /// </summary>
    public class ResourceMetaEditorView : View
    {
        private readonly StringLocalizedEditorView _localizedEditor;

        private readonly Label _header;
        private readonly StringValueView _title;
        private readonly StringValueView _description;
        private readonly TextField _url;

        /// <summary> Whether this record is the one a level's CARD names - see
        /// <see cref="BH.Core.Utils.ResourceCreditUtils"/> for who reads it and why the record
        /// answers rather than the client guessing. </summary>
        private readonly Toggle _featured;

        private readonly SourcesEditorView _sources;
        private readonly LicenseValueView _license;
        private readonly AuthorsEditorView _authors;
        private readonly Button _apply;
        private readonly Button _remove;
        private readonly Button _cancel;
        private readonly Button _close;

        private readonly KeybindingsService _keybindings;
        private IDisposable _cancelDisposable;

        private readonly CompositeDisposable _disposables = new(8);

        private Action<ResourceMeta> _onCommitted;
        private Action _onRemoved;
        private ResourceMeta _draft;

        private readonly ILocalizedText _text;

        public ResourceMetaEditorView(StringLocalizedEditorView localizedEditor,
            EditorSettings editorSettings, ILocalizedText text, VisualElement root,
            KeybindingsService keybindings) : base(root)
        {
            _keybindings = keybindings;
            _text = text;
            _localizedEditor = localizedEditor;

            _header = Root.Q<Label>("resource-meta-header");
            _title = new StringValueView(Root.Q<VisualElement>("resource-meta-title"), _text);
            _description = new StringValueView(Root.Q<VisualElement>("resource-meta-description"), _text);
            _url = Root.Q<TextField>("resource-meta-url");
            _featured = Root.Q<Toggle>("resource-meta-featured");
            _sources = new SourcesEditorView(Root.Q<VisualElement>("resource-meta-sources-list"),
                Root.Q<Button>("resource-meta-sources-add"), editorSettings.Templates.SourceItem,
                localizedEditor, _text);
            _license = new LicenseValueView(Root.Q<VisualElement>("resource-meta-license"), _text,
                editorSettings.LicenseInfo);
            _authors = new AuthorsEditorView(Root.Q<VisualElement>("resource-meta-authors-list"),
                Root.Q<Button>("resource-meta-authors-add"), editorSettings.Templates.AuthorItem,
                localizedEditor, _text);
            _apply = Root.Q<Button>("apply");
            _remove = Root.Q<Button>("remove");
            _cancel = Root.Q<Button>("cancel");
            _close = Root.Q<Button>("close");

            _url.isDelayed = true;
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _title.ValueChanged.Subscribe(value => _draft.ResourceTitle = value).AddTo(_disposables);
            _title.EditLocalizedRequested.Subscribe(_ => OnEditLocalizedTitle()).AddTo(_disposables);
            _description.ValueChanged.Subscribe(value => _draft.ResourceDescription = value).AddTo(_disposables);
            _description.EditLocalizedRequested.Subscribe(_ => OnEditLocalizedDescription()).AddTo(_disposables);
            _license.ValueChanged.Subscribe(value => _draft.ResourceLicense = value).AddTo(_disposables);
            _authors.Changed.Subscribe(value => _draft.ResourceAuthors = value).AddTo(_disposables);
            _sources.Changed.Subscribe(value => _draft.ResourceSources = value).AddTo(_disposables);

            _apply.SubscribeCallback<ClickEvent>(OnApplyClicked).AddTo(_disposables);
            _remove.SubscribeCallback<ClickEvent>(OnRemoveClicked).AddTo(_disposables);
            _cancel.SubscribeCallback<ClickEvent>(OnCancelClicked).AddTo(_disposables);
            _close.SubscribeCallback<ClickEvent>(OnCancelClicked).AddTo(_disposables);
            Root.SubscribeBackdropClose(Hide).AddTo(_disposables);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _cancelDisposable?.Dispose();
            _disposables.Dispose();
            _title.Dispose();
            _description.Dispose();
            _license.Dispose();
            _authors.Dispose();
            _sources.Dispose();
        }

        // Escape closes it, subscribed while shown and dropped when hidden - the shape every
        // modal in this project uses, see KeybindingsService.SubscribeCancelWindow.
        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings.SubscribeCancelWindow(Hide);
        }

        protected override void HideImpl()
        {
            base.HideImpl();
            _cancelDisposable?.Dispose();
            _cancelDisposable = null;
            _onCommitted = null;
            _onRemoved = null;
            _title.Unbind();
            _description.Unbind();
            _license.Unbind();
        }

        // Add, edit and remove are all this one screen: a resource with no record opens a blank one
        // that Apply creates, an existing record opens filled, and Remove drops it. Remove is hidden
        // when there is nothing to remove yet, rather than disabled - there is no state to explain.

        /// <summary> Opens the editor on a copy of current (or a fresh record for the given resource
        /// when current is null), invoking onCommitted once on Apply, onRemoved once on Remove, and
        /// neither on Cancel/Close. </summary>
        public void Open(ResourceMeta current, ResourceType resourceType, TypedResourceId resourceId,
            Action<ResourceMeta> onCommitted, Action onRemoved = null)
        {
            _onCommitted = onCommitted;
            _onRemoved = onRemoved;
            _remove.style.display = current != null && onRemoved != null
                ? DisplayStyle.Flex
                : DisplayStyle.None;
            _draft = current?.Copy() ?? new ResourceMeta
            {
                ResourceType = resourceType,
                ResourceId = resourceId,
            };

            // Type/id identify which resource the record is about and are never edited here - they
            // come from the resource the author clicked, so an edited record can never drift onto
            // a different resource.
            _draft.ResourceType = resourceType;
            _draft.ResourceId = resourceId;

            _header.text = _text.Get("settings_level-settings_resource-meta-header",
                _text.GetOr(EnumKeys.Key(resourceType), resourceType.ToString()), resourceId.value);
            _title.Bind(_draft.ResourceTitle);
            _description.Bind(_draft.ResourceDescription);
            _url.SetValueWithoutNotify(_draft.ResourceUrl);
            _featured.SetValueWithoutNotify(_draft.ResourceFeatured);
            _sources.Bind(_draft.ResourceSources);
            _license.Bind(_draft.ResourceLicense);
            _authors.Bind(_draft.ResourceAuthors);

            Show();
        }

        private void OnEditLocalizedTitle()
            => _localizedEditor.Open(_draft.ResourceTitle, value =>
            {
                _draft.ResourceTitle = value;
                _title.Bind(value);
            });

        private void OnEditLocalizedDescription()
            => _localizedEditor.Open(_draft.ResourceDescription, value =>
            {
                _draft.ResourceDescription = value;
                _description.Bind(value);
            });

        private void OnApplyClicked(ClickEvent evt)
        {
            _draft.ResourceUrl = _url.value ?? string.Empty;
            _draft.ResourceFeatured = _featured.value;

            var committed = _draft.Copy();
            var callback = _onCommitted;
            Hide();
            callback?.Invoke(committed);
        }

        private void OnRemoveClicked(ClickEvent evt)
        {
            var callback = _onRemoved;
            Hide();
            callback?.Invoke();
        }

        private void OnCancelClicked(ClickEvent evt) => Hide();
    }
}