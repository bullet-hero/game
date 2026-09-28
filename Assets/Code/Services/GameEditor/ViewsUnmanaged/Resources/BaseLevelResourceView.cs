using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using BH.GameEditor;
using BH.GameEditor.Operations;
using BH.GameEditor.Services;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Interfaces.Primitives;
using BH.SDK.Models.Meta;
using BH.SDK.Models.Primitives.Resources;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using BH.Services.Shared.Progress;
using BH.Shared.Async;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged.Resources
{
    /// <summary>
    /// Common list/add/remove/reimport/preview wiring for a single level resource category
    /// (Textures, Fonts, Audios - see LevelTexturesView/LevelFontsView/LevelAudiosView).
    /// Subclasses only supply the type-specific glue (which list, how to read/label an entry,
    /// which LevelResourcesService calls to make, and - optionally - a preview, since not every
    /// resource type has one; the default BindPreview/UnbindPreview are no-ops). Generic over the
    /// concrete resource id type (AudioResourceId/FontResourceId/TextureResourceId, ...) so
    /// subclasses work with their own id end-to-end, no TypedResourceId wrap/unwrap at the boundary.
    /// </summary>
    public abstract class BaseLevelResourceView<TId> : View where TId : struct, IPrimitiveInt
    {
        protected readonly GameData GameData;
        protected readonly LevelResourcesService ResourcesService;
        private readonly FileSystemService _fileSystem;
        private readonly BusyGateService _busy;
        private readonly EditorSettings _editorSettings;
        private readonly ResourceMetaEditorView _metaEditor;
        private readonly LevelEditor _levelEditor;
        private readonly OperationPool _operationPool;

        /// <summary>Held so a subclass can name its file-picker caption by key.</summary>
        protected readonly ILocalizedText Text;

        private readonly ListView _list;
        private readonly LocalizedEnumDropdown<ResourceUriType> _uriType;
        private readonly TextField _uri;
        private readonly Button _browse;
        private readonly Button _add;

        private readonly AsyncRunner<ClickEvent> _addRunner;
        private readonly CompositeDisposable _disposables = new(16);

        // Every VisualElement MakeItem ever produced - the ListView pool reuses these for the
        // lifetime of the view, so this is also "every currently-existing row", used to force
        // preview cleanup (e.g. stop playing audio) when the whole view is hidden, not just when
        // an individual row is unbound.
        private readonly List<VisualElement> _pooledElements = new();

        protected BaseLevelResourceView(GameData gameData, LevelResourcesService resourcesService,
            FileSystemService fileSystem, EditorSettings editorSettings,
            ResourceMetaEditorView metaEditor, LevelEditor levelEditor, OperationPool operationPool,
            BusyGateService busy, ResourceDeleteConfirmView deleteConfirm,
            ILocalizedText text,
            string listName, string uriTypeName, string uriName, string browseName, string addName,
            VisualElement root) : base(root)
        {
            GameData = gameData;
            DeleteConfirm = deleteConfirm;
            ResourcesService = resourcesService;
            _fileSystem = fileSystem;
            _busy = busy;
            _editorSettings = editorSettings;
            _metaEditor = metaEditor;
            _levelEditor = levelEditor;
            _operationPool = operationPool;
            Text = text;

            _list = Root.Q<ListView>(listName);
            // THE CHOICES ARE BUILT HERE, NOT AUTHORED IN THE UXML, and that is what makes them
            // translatable at all: a `choices=` attribute is three CLR member names and no key can
            // reach them. `LocalizedEnumDropdown` fills the list from `EnumKeys` and refills it when
            // the language changes, falling back to the member's own name for a key the table does
            // not carry yet - so the worst case is exactly what was shown before.
            //
            // The three values are named rather than taken from the enum: `Undefined` is the absence
            // of an answer and `StreamingAssets` names content the GAME ships, neither of which a
            // level resource may be.
            _uriType = new LocalizedEnumDropdown<ResourceUriType>(Root.Q<DropdownField>(uriTypeName),
                text, UriTypes);
            _uri = Root.Q<TextField>(uriName);
            _browse = Root.Q<Button>(browseName);
            _add = Root.Q<Button>(addName);

            _list.makeItem = MakeItem;
            _list.bindItem = BindItem;
            _list.unbindItem = UnbindItem;
            _list.selectionType = SelectionType.None;

            _browse.SetEnabled(_fileSystem.CanPickFile); // see FileSystemService's capabilities

            _addRunner = new AsyncRunner<ClickEvent>(OnAddClicked);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _uriType.Register().AddTo(_disposables);

            // SEEDED, because `LocalizedEnumDropdown.Value` starts at `default(TEnum)` and this
            // enum's default is `Undefined` - the one value that names no source at all. The field
            // itself opens on row 0 (`index="0"` in the markup), so without this the dropdown reads
            // "Level path" while Create is told the author picked nothing.
            _uriType.SetValueWithoutNotify(ResourceUriType.LevelPath);
            _browse.SubscribeCallback<ClickEvent>(OnBrowseClicked).AddTo(_disposables);
            _add.SubscribeCallback<ClickEvent>(_addRunner.CallAsync).AddTo(_disposables);
            _addRunner.AddTo(_disposables);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }

        protected override void ShowImpl()
        {
            base.ShowImpl();
            Refresh();
        }

        protected override void HideImpl()
        {
            base.HideImpl();
            // Leaving the tab/screen resets any live preview (e.g. stops playing audio) even for
            // rows the ListView never explicitly unbound (it was just hidden, not cleared).
            foreach (var element in _pooledElements)
                UnbindPreview(element, (ItemState)element.userData);
        }

        protected void Refresh()
        {
            if (!GameData.ValidLevel) return;
            _list.itemsSource = GetResources();
            _list.RefreshItems();
        }

        // The remove/reimport/preview click handlers are wired ONCE per pooled element here (not
        // in BindItem, which runs every time a row is rebound to a different index/resource) -
        // wiring `clicked +=` directly inside BindItem would stack a new handler on every rebind
        // without ever removing the old one. BindItem only repoints ItemState's delegates.
        private VisualElement MakeItem()
        {
            var element = _editorSettings.Templates.LevelResourceItem.Instantiate();
            var state = new ItemState();
            element.userData = state;
            _pooledElements.Add(element);

            element.Q<Button>("metadata").clicked += () => state.OnMetadata?.Invoke();
            element.Q<Button>("reimport").clicked += () => state.OnReimport?.Invoke();
            element.Q<Button>("remove").clicked += () => state.OnRemove?.Invoke();
            element.Q<Button>("preview-audio-play").clicked += () => state.OnPreviewClicked?.Invoke();
            return element;
        }

        protected sealed class ItemState
        {
            public Action OnRemove;
            public Action OnReimport;
            public Action OnMetadata;
            public Action OnPreviewClicked;
        }

        private void BindItem(VisualElement element, int index)
        {
            var resourceId = GetResourceIdAt(index);
            var uri = GetResourceUriAt(index);
            element.Q<Label>("name").text = $"{resourceId.Value}: {uri}";

            var state = (ItemState)element.userData;
            state.OnRemove = () => AskRemove(resourceId);
            state.OnReimport = () => ReimportImpl(resourceId).Forget();
            state.OnMetadata = () => OpenMetadata(resourceId);

            BindPreview(element, state, resourceId);
        }

        // A resource's UGC record is edited from the resource itself rather than from a separate
        // list on the Metadata tab: a record is only ever about one resource, and a list that has to
        // be kept in step with the actual resources is a list that can drift out of step with them.
        // ResourcesMeta stays where it is - only who opens the editor changed.
        private void OpenMetadata(TId resourceId)
        {
            if (!GameData.ValidLevel) return;

            var typedId = new TypedResourceId(resourceId.Value);
            _metaEditor.Open(FindRecord(typedId), MetaResourceType, typedId,
                committed => CommitRecord(typedId, committed), () => RemoveRecord(typedId));
        }

        private ResourceMeta FindRecord(TypedResourceId resourceId)
        {
            foreach (var record in GameData.MetaInfo.Meta.ResourcesMeta)
            {
                if (record.ResourceType == MetaResourceType && record.ResourceId == resourceId) return record;
            }

            return null;
        }

        private void CommitRecord(TypedResourceId resourceId, ResourceMeta committed)
        {
            var records = new List<ResourceMeta>();
            var replaced = false;

            foreach (var record in GameData.MetaInfo.Meta.ResourcesMeta)
            {
                if (record.ResourceType == MetaResourceType && record.ResourceId == resourceId)
                {
                    records.Add(committed);
                    replaced = true;
                    continue;
                }

                records.Add(record.Copy());
            }

            if (!replaced) records.Add(committed);

            ExecuteRecords(records);
        }

        private void RemoveRecord(TypedResourceId resourceId)
        {
            var records = new List<ResourceMeta>();
            foreach (var record in GameData.MetaInfo.Meta.ResourcesMeta)
            {
                if (record.ResourceType == MetaResourceType && record.ResourceId == resourceId) continue;
                records.Add(record.Copy());
            }

            ExecuteRecords(records);
        }

        private void ExecuteRecords(List<ResourceMeta> records)
        {
            var operation = _operationPool.Get<OpMetaResourcesMeta>();
            operation.Init(records);
            _levelEditor.Execute(operation, GameData);
        }

        private void UnbindItem(VisualElement element, int index)
        {
            UnbindPreview(element, (ItemState)element.userData);
        }

        // A REIMPORT IS A WRITE INTO THE REGISTRY, so it takes the single busy slot like every
        // other one. It is the only resource action that never did: the row button fired
        // `ReimportImpl(...).Forget()` with nothing in front of it, and two presses ran
        // RemoveUserTexture/AddUserTexture twice over the same id - the second Remove landing on an
        // entry the first had already taken out, and both Adds registering a BatchMaterialID under
        // it, which is exactly the desync ReimportTexture's own comment exists to prevent.
        private async UniTask ReimportImpl(TId resourceId)
        {
            if (!_busy.TryEnter(out var slot)) return;
            using var _ = slot;

            await Reimport(resourceId);
            Refresh();
        }

        /// <summary> What a level resource may be fetched from, in the order the dropdown offers
        /// them. </summary>
        private static readonly ResourceUriType[] UriTypes =
        {
            ResourceUriType.LevelPath,
            ResourceUriType.AbsolutePath,
            ResourceUriType.DirectUrl,
        };

        private ResourceUriType GetUriType() => _uriType.Value.Value;

        // ANDROID PUTS A `content://` URI IN THIS FIELD, and that is legal for `LevelPath` and
        // nothing else: `LevelResourcesService.ResolveUri` COPIES a LevelPath resource into the
        // level folder, so the uri only has to survive until that copy. `AbsolutePath` keeps the
        // string forever and a document grant does not, which is why the picker is offered for one
        // and not the other where paths are not real.
        private async void OnBrowseClicked(ClickEvent evt)
        {
            var uriType = GetUriType();
            if (uriType != ResourceUriType.LevelPath && uriType != ResourceUriType.AbsolutePath)
                return; // nothing to browse for a URL
            if (uriType == ResourceUriType.AbsolutePath && !_fileSystem.CanUseRawPaths) return;

            var picked = await _fileSystem.OpenFileAsync(BrowseTitle, BrowseExtensions);
            if (!string.IsNullOrEmpty(picked))
                _uri.value = picked;
        }

        private async UniTask OnAddClicked(ClickEvent evt, CancellationToken token)
        {
            var uri = _uri.value;
            if (string.IsNullOrWhiteSpace(uri)) return;

            if (await Add(GetUriType(), uri, token))
            {
                _uri.SetValueWithoutNotify(string.Empty);
                Refresh();
            }
        }

        /// <summary> Which resource family this tab manages - the other half of a ResourceMeta
        /// record's identity, alongside the resource id. </summary>
        protected abstract ResourceType MetaResourceType { get; }

        /// <summary> The question in front of deleting a referenced resource, shared by every
        /// tab that extends this one. </summary>
        protected ResourceDeleteConfirmView DeleteConfirm { get; }

        protected abstract string BrowseTitle { get; }
        protected abstract string BrowseExtensions { get; }
        protected abstract IList GetResources();
        protected abstract TId GetResourceIdAt(int index);
        protected abstract string GetResourceUriAt(int index);
        protected abstract UniTask<bool> Add(ResourceUriType uriType, string uri, CancellationToken token);
        protected abstract void Remove(TId resourceId);

        // WHAT STILL POINTS AT THIS, asked before the delete rather than discovered after it.
        // Zero is the default and means "this family cannot be referenced at all", which is
        // the honest answer for a tab that has not been taught to count - never a claim that
        // nothing does.

        /// <summary> How many places in the level still reference this resource. </summary>
        protected virtual int CountReferences(TId resourceId) => 0;

        // THE QUESTION IS ASKED ONLY WHEN THE ANSWER IS NOT ZERO. A resource nothing points
        // at is deleted straight through - a confirmation that always appears is one an
        // author learns to dismiss without reading, and then the one that mattered goes with
        // it. Undo puts the resource back either way - and its licensing record with it, at the
        // index it held, which is the only thing that makes deleting the record alongside the
        // resource safe at all (ResourceMetaSync). What undo does NOT put back is the file it was
        // imported from, which is why this asks at all.
        private void AskRemove(TId resourceId)
        {
            var references = CountReferences(resourceId);
            if (references <= 0)
            {
                RemoveNow(resourceId);
                return;
            }

            DeleteConfirm.Ask(references, () => RemoveNow(resourceId));
        }

        private void RemoveNow(TId resourceId)
        {
            Remove(resourceId);
            Refresh();
        }

        protected abstract UniTask Reimport(TId resourceId);

        /// <summary> Not every resource type has a preview (e.g. fonts don't - see LevelFontsView) - default
        /// is a no-op, the shared template's preview elements just stay hidden. </summary>
        protected virtual void BindPreview(VisualElement element, ItemState state, TId resourceId)
        {
        }

        /// <summary> Called when a row is recycled for a different resource, AND when the whole view is
        /// hidden - must fully reset any live preview state (e.g. stop playing audio), not just pause it. </summary>
        protected virtual void UnbindPreview(VisualElement element, ItemState state)
        {
            state.OnPreviewClicked = null;
        }
    }
}