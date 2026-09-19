using System.Collections.Generic;
using System.Threading;
using BH.Core.Utils;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Composites.Fields;
using BH.GameEditor.Operations;
using BH.GameEditor.Operations.Objects;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Services.GameEditor.Inspector.Contextual;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Models.Search;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.GameEditor.Views.Brief;
using BH.Services.GameEditor.Views.Values;
using BH.Services.Shared;
using BH.Shared.Async;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using Cysharp.Threading.Tasks;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;
using BH.Services.Shared.Search.Models;

namespace BH.Services.GameEditor.Inspector
{
    public class InspectorRectView : BaseInspectorObjectView<RectObject>
    {
        private readonly SelectionService _selection;
        private readonly SearchPickerView _picker;
        private readonly PrefabModeService _prefabModeService;
        private readonly LevelPrefabsService _levelPrefabs;

        private readonly BriefInfoView _brief;

        // A checkbox, not the old eye icon: RectObject.Active gates rendering AND collision, so the
        // control has to read as a state of the object rather than as "shown in the editor".

        private readonly Toggle _active;
        private readonly Button _selectParent;
        private readonly Button _parent;
        private readonly Button _delete;

        private readonly DropdownField _objectType;
        private readonly TextField _objectName;

        private readonly FrameSpanView _span;
        private readonly VisualElement _spanBlock;
        private readonly VisualElement _spanRow;

        private static readonly ValueRange FrameDurationRange =
            ValueRange.Of(FrameRules.MinFrameDuration, PrefabRules.MaxFrameDuration);

        // A TEMPLATE ROOT'S LENGTH IS THE TEMPLATE'S, and this row is where the author edits it -
        // it takes the span row's place, which is hidden for a root exactly because Prefab.Root has
        // no span of its own. Same number the Prefab tab's own Frame Length field writes
        // (InspectorPrefabModeView), same operation; two surfaces answering one question, because
        // the root is what an author selects to say "the template itself" and the tab is where the
        // template's resource-level settings live.
        private readonly IntegerField _rootLength;
        private readonly VisualElement _rootLengthRow;

        private static readonly ValueRange LayerRange =
            ValueRange.Of(ValueRules.MinLayer, ValueRules.MaxLayer);

        private readonly IntegerField _layer;
        private readonly IntegerField _globalLayer;

        private readonly OverrideToggle _nameOverride;
        private readonly OverrideToggle _activeOverride;
        private readonly OverrideToggle _parentOverride;
        private readonly OverrideToggle _spanOverride;
        private readonly OverrideToggle _layerOverride;

        private readonly FrameSpanContextService _spanContext;

        private readonly AsyncRunner<ChangeEvent<string>> _nameChangedRunner;
        private readonly AsyncRunner<ChangeEvent<int>> _layerChangedRunner;
        private readonly AsyncRunner<ChangeEvent<int>> _rootLengthChangedRunner;

        public InspectorRectView(LevelEditor editor, OperationPool operationPool, EditorSettings editorSettings,
            GameData gameData, SelectionService selection, SearchPickerView picker,
            PrefabModeService prefabModeService, LevelPrefabsService levelPrefabs,
            FrameSpanContextService spanContext, ILocalizedText loc, VisualElement root)
            : base(editor, operationPool, editorSettings, gameData, loc, root)
        {
            _spanContext = spanContext;
            _selection = selection;
            _picker = picker;
            _prefabModeService = prefabModeService;
            _levelPrefabs = levelPrefabs;

            _brief = new BriefInfoView(root, loc);

            _active = root.Q<Toggle>("inspector-active");
            _selectParent = root.Q<Button>("inspector-select-parent");
            _parent = root.Q<Button>("inspector-parent-btn");
            _delete = root.Q<Button>("inspector-delete");

            _objectType = root.Q<DropdownField>("inspector-type");
            _objectName = root.Q<TextField>("inspector-name");

            _span = new FrameSpanView(editorSettings.Templates.FrameSpanView,
                gameData.Settings.GameEditor.Interface.DirtyFieldDelay)
            {
                FramerateSource = () => GameData.ValidLevel ? GameData.Level.Settings.Fps : 0,
            };
            _spanBlock = root.Q<VisualElement>("inspector-span");
            _spanBlock?.Add(_span);
            _spanRow = root.Q<VisualElement>("inspector-span-row");
            _rootLength = root.Q<IntegerField>("inspector-root-length");
            _rootLengthRow = root.Q<VisualElement>("inspector-root-length-row");
            _layer = root.Q<IntegerField>("inspector-layer");
            _globalLayer = root.Q<IntegerField>("inspector-global-layer");

            _objectName.isDelayed = true;
            _layer.isDelayed = true;
            _rootLength.isDelayed = true;
            ValueFieldClamp.SetRangeTooltip(_rootLength, FrameDurationRange);
            // The Layer field comes from EditorScreen.uxml, so it cannot be swapped for a
            // BoundedIntFieldRow without editing that file - the bound is applied on commit and
            // shown on hover instead. _globalLayer is read-only (LayerMath's parent-chain sum), so
            // it is deliberately left alone: its value is derived, not authored.
            ValueFieldClamp.SetRangeTooltip(_layer, LayerRange);

            _nameChangedRunner = new AsyncRunner<ChangeEvent<string>>(OnNameChanged,
                gameData.Settings.GameEditor.Interface.DirtyFieldDelay);
            _layerChangedRunner = new AsyncRunner<ChangeEvent<int>>(OnLayerChanged,
                gameData.Settings.GameEditor.Interface.DirtyFieldDelay);
            _rootLengthChangedRunner = new AsyncRunner<ChangeEvent<int>>(OnRootLengthChanged,
                gameData.Settings.GameEditor.Interface.DirtyFieldDelay);

            _nameOverride = new OverrideToggle(editor, operationPool, gameData,
                root.Q<Toggle>("inspector-name-override"), ModificationFields.Name);
            _activeOverride = new OverrideToggle(editor, operationPool, gameData,
                root.Q<Toggle>("inspector-active-override"), ModificationFields.Active);
            _parentOverride = new OverrideToggle(editor, operationPool, gameData,
                root.Q<Toggle>("inspector-parent-override"), ModificationFields.ParentObjectId);

            // The span block is three rows tall, so the dot's own `align-self: center` would put it
            // level with End rather than with the field it describes. FrameSpanView owns a slot
            // centred on the Start+End pair instead - moving the dot there rather than restyling it
            // keeps every override dot in the inspector one identical control.
            var spanOverrideToggle = root.Q<Toggle>("inspector-span-override");
            if (spanOverrideToggle != null) _span.OverrideSlot?.Add(spanOverrideToggle);
            // TWO FIELDS ON ONE DOT, and they are the same row's two ways of diverging: Span is what
            // a materialized CHILD's span override is keyed by, PlacementDuration what a PLACEMENT's
            // own length is (its start and anchors stay its authored fields, so there is nothing
            // else of this block to override). One dot either way - the author is looking at one
            // span, not at two mechanisms.
            _spanOverride = new OverrideToggle(editor, operationPool, gameData, spanOverrideToggle,
                ModificationFields.Span, ModificationFields.PlacementDuration);
            _layerOverride = new OverrideToggle(editor, operationPool, gameData,
                root.Q<Toggle>("inspector-layer-override"), ModificationFields.Layer);
        }

        protected override void BindImpl()
        {
            RefreshFields();

            _active.SubscribeCallbackValue(OnActiveChanged).AddTo(BindDisposables);
            _selectParent.SubscribeCallback<ClickEvent>(OnSelectParentClicked).AddTo(BindDisposables);
            _parent.SubscribeCallback<ClickEvent>(OnParentClicked).AddTo(BindDisposables);
            _delete.SubscribeCallback<ClickEvent>(OnDeleteClicked).AddTo(BindDisposables);

            _objectType.SubscribeCallbackValue(OnObjectTypeChanged).AddTo(BindDisposables);
            _objectName.SubscribeCallbackValue(_nameChangedRunner.CallAsync).AddTo(BindDisposables);
            _span.ValueChanged.Subscribe(OnSpanChanged).AddTo(BindDisposables);
            _layer.SubscribeCallbackValue(_layerChangedRunner.CallAsync).AddTo(BindDisposables);
            _rootLength.SubscribeCallbackValue(_rootLengthChangedRunner.CallAsync).AddTo(BindDisposables);

            Editor.AnyApplied.Subscribe(OnOperationApplied).AddTo(BindDisposables);
        }

        protected override void UnbindImpl()
        {
            _nameChangedRunner.Cancel();
            _span.Unbind();
            _layerChangedRunner.Cancel();
            _rootLengthChangedRunner.Cancel();
            _brief.Clear();
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _brief.Dispose();
        }

        private void OnOperationApplied(LevelEditorOperation operation) => RefreshFields();

        private void RefreshFields()
        {
            // The bound objects can be gone by the time this runs: LevelEditor fires AnyApplied
            // synchronously, and InspectorView's rebind is scheduled for the next frame, so a delete
            // lands here first. Objects re-resolves by id, so "gone" reads as an empty set.
            var objects = Objects;
            if (objects.Count == 0) return;

            _brief.Set(BriefInfoFormatter.ForObjects(objects, GameData?.ActiveObjectScope));

            RefreshActive();

            // A TEMPLATE ROOT IS NOT REPARENTABLE AND NOT DELETABLE, and neither is a refusal the
            // author has to discover: the buttons are off. It has no parent inside the template - it
            // is what the template's top level hangs off - and deleting it would leave a template
            // that materializes onto nothing. The operations refuse it too (OpLevelObjectParent,
            // OpLevelDeleteObject); this is the affordance on top of that, never a substitute.
            var isRoot = FrameSpanContextService.IsTemplateRoot(Object);

            var parentAgrees = MixedValue.AllEqual(objects, o => o.ParentObjectId);
            MixedValueUI.Write(_parent, !parentAgrees, GetParentText());
            _parent.SetEnabled(!isRoot);
            _delete.SetEnabled(!isRoot);

            // Leads somewhere singular - one parent to select - so a multi-selection has no answer.
            _selectParent.SetEnabled(!isRoot && !IsMulti
                                             && (TryResolveSelectableParentId(out _) || IsUnparentedInPrefabMode()));

            // A PrefabObject placement can't be swapped to/from another type via this generic
            // dropdown (it needs a PrefabId at creation, and carries a materialized subtree - see
            // OpLevelChangeObjectType's own guard) - shown, but disabled, rather than hidden, so its
            // type is still visible at a glance. With several selected, one placement among them is
            // enough to disable it: the operation refuses that object either way.
            var anyPrefabObject = false;
            for (var i = 0; i < objects.Count; i++)
                if (objects[i].GetModelType() == ObjectType.PrefabObject)
                    anyPrefabObject = true;

            var typeAgrees = MixedValue.TryGetCommon(objects, o => o.GetModelType(), out var commonType);
            _objectType.SetEnabled(!anyPrefabObject);
            _objectType.SetValueWithoutNotify(_objectType.choices[(int)commonType]);
            MixedValueUI.Set(_objectType, !typeAgrees);

            MixedValueUI.Write(_objectName, !MixedValue.AllEqual(objects, o => o.Name), Object.Name);

            // THE ROOT GETS NO SPAN BLOCK AT ALL, not a disabled one - it gets the Frame Length row
            // in that place instead. Prefab.Root's own Span is read by nothing (the template has
            // exactly one timeline and the root's own span duration IS it), and a field that
            // number and then ignores it is worse than one that is not there. The anchors go with
            // it: an anchor means "this edge follows the parent's" and the root has no parent
            // inside the template. What an author DOES want to set here is the template's length,
            // which is why the swap is a swap rather than a deletion - the two rows answer the same
            // question ("how long is this thing") for the two kinds of object.
            //
            // The _objectType row above takes the OPPOSITE idiom on purpose - shown and disabled -
            // because a placement's type is real information an author wants to read. A span that
            // means nothing is not.
            if (_spanRow != null)
                _spanRow.style.display = isRoot ? DisplayStyle.None : DisplayStyle.Flex;

            RefreshRootLength(isRoot);

            if (isRoot)
            {
                _span.Unbind();
            }
            else
            {
                _span.Bind(Object.Span, _spanContext.GetParentSpan(Object), Object.ObjectId.value);
                _span.SetMixed(SpanMixedMask(objects),
                    !MixedValue.AllEqual(objects, o => o.Span.IsAnchoredStart),
                    !MixedValue.AllEqual(objects, o => o.Span.IsAnchoredEnd));

                // EVERY OBJECT'S LENGTH IS TYPEABLE, placements included. A placement's length is
                // its template's by DEFAULT and its own once it diverges: OpLevelObjectSpan records
                // the written duration as a (PrefabRoot, PlacementDuration) override, which is what
                // survives the ApplyRoot of the next resync - and removing that override in the
                // Modifications list below is what puts the placement back on the template's length.
                _span.SetLengthEditable(true);
            }

            // Both are pinned on a root and nothing reads either (RulePrefabRootFixed): Active is
            // always true and Layer always 0, because a PLACEMENT owns both. Read-only rather than
            // hidden - unlike the span, these two do say something true about what the root is.
            _active.SetEnabled(!isRoot);
            _layer.SetEnabled(!isRoot);

            MixedValueUI.Write(_layer, !MixedValue.AllEqual(objects, o => o.Layer), Object.Layer);
            MixedValueUI.Write(_globalLayer,
                !MixedValue.AllEqual(objects, o => LayerMath.GetGlobalLayer(o, GameData.ActiveObjectScope)),
                LayerMath.GetGlobalLayer(Object, GameData.ActiveObjectScope));

            _nameOverride.Refresh(ObjectIds);
            _activeOverride.Refresh(ObjectIds);
            _parentOverride.Refresh(ObjectIds);
            _spanOverride.Refresh(ObjectIds);
            _layerOverride.Refresh(ObjectIds);
        }

        // Hidden for everything else, and single-target by nature: the template's length is one
        // number, so a multi-selection that happens to include the root has no answer for it. The
        // template is read out of PrefabModeService rather than off the root itself, because a
        // RectObject does not know which Prefab owns it as its root.
        private void RefreshRootLength(bool isRoot)
        {
            if (_rootLengthRow == null) return;

            var prefab = _prefabModeService.ActivePrefab;
            var shown = isRoot && !IsMulti && prefab != null;
            _rootLengthRow.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
            if (shown) _rootLength.SetValueWithoutNotify(prefab.Root.Span.FrameDuration);
        }

        private static ValueMixedMask SpanMixedMask(IReadOnlyList<RectObject> objects)
            => MixedValue.Mask(objects,
                o => o.Span.StartFrame,
                o => o.Span.EndFrame,
                o => o.Span.FrameDuration);

        // THERE IS NO "OPEN PARENT PREFAB" BUTTON HERE ANY MORE. It used to sit in this section and
        // enter Prefab Mode for whatever template the bound object led into - the placement itself,
        // or the placement whose ObjectIds a materialized child appears in. The way in is the
        // Prefab tab's own "Edit Prefab" (InspectorPrefabView) and the prefab resource list, i.e.
        // the surfaces that describe a TEMPLATE; the Object tab describes one object in this scope,
        // and a second entry point on it duplicated that with no scope of its own to act in.
        //
        // The cost is the materialized-child shortcut: a child has no Prefab tab, so reaching its
        // template now means selecting the placement first. The string key
        // (editor_inspector-open-parent_prefab) is left in the table - an orphan key costs nothing
        // and removing one is a separate, destructive sync.

        // Every handler below skips PER TARGET rather than returning early on the representative:
        // "they are all already 8" is the only case worth skipping, and checking only the first
        // object would suppress a legitimate "make them all 8" whenever the first one already was.
        private void OnActiveChanged(ChangeEvent<bool> evt)
        {
            var value = evt.newValue;
            ExecuteForAll<OpLevelObjectActive>((operation, obj) =>
            {
                if (obj.Active == value) return false;
                operation.Init(obj.ObjectId, value);
                return true;
            });
        }

        private void OnObjectTypeChanged(ChangeEvent<string> evt)
        {
            var targetType = (ObjectType)_objectType.index;
            if (targetType == ObjectType.PrefabObject) return;

            ExecuteForAll<OpLevelChangeObjectType>((operation, obj) =>
            {
                // Never build an OpLevelChangeObjectType targeting a PrefabObject - that type is
                // unsupported in either direction. The dropdown is already disabled when the
                // selection holds one; this is the defensive half.
                var current = obj.GetModelType();
                if (current == ObjectType.PrefabObject || current == targetType) return false;

                operation.Init(obj.ObjectId, targetType);
                return true;
            });

            // The objects are REPLACED by the change, so every view bound to them has to rebind -
            // re-asserting the same ids is what drives that (see SelectionService.ReaffirmSelection).
            _selection.ReaffirmSelection();
        }

        private void OnParentClicked(ClickEvent evt)
        {
            var inPrefabMode = GameData.ActivePrefabId != null;

            // ONE OPTION FOR TWO IDS INSIDE A TEMPLATE, and that is the point: "no parent" and
            // "the root" describe one arrangement there - an unset ParentObjectId resolves to
            // ObjectId.PrefabRoot everywhere that reads one (see ObjectId.PrefabRoot), so offering
            // both was offering the same answer twice, one of them under a name that denied the
            // root exists. The row writes PrefabRoot, the id that SAYS it, and reads as current for
            // either. Null stays authorable data a file may hold; nothing here mints a new one.
            //
            // Outside a template the pair is No Parent and the camera, which are genuinely
            // different: Camera is a level-global reserved object with a transform of its own, and
            // no parent is no parent. PrefabRoot means nothing there, and the camera means nothing
            // inside a template - they are mutually exclusive by scope, not merely both offered.
            var options = new List<SearchFixedOption>(2);

            if (inPrefabMode)
            {
                options.Add(new SearchFixedOption("editor_search-option_prefab-root",
                    SearchPayload.Of(ObjectId.PrefabRoot),
                    Object.ParentObjectId == ObjectId.PrefabRoot
                    || Object.ParentObjectId == ObjectId.Null,
                    "editor_search-option_prefab-root-note"));
            }
            else
            {
                options.Add(new SearchFixedOption("editor_inspector-parent_btn",
                    SearchPayload.Of(ObjectId.Null),
                    Object.ParentObjectId == ObjectId.Null,
                    "editor_search-option_object-span",
                    Object.Span.StartFrame, Object.Span.LastFrame));
                options.Add(new SearchFixedOption("editor_search-option_camera", SearchPayload.Of(ObjectId.Camera),
                    Object.ParentObjectId == ObjectId.Camera, "editor_search-option_camera-note"));
            }

            _picker.Open(new SearchPickerRequest(
                SearchQuery.Locked(SearchDomain.Object)
                    .WithExcludedSubtree(Object.ObjectId)
                    .WithDepthFit(Object.ObjectId),
                SearchPayload.Of(Object.ParentObjectId),
                payload => OnParentPicked(payload.AsObjectId()),
                Loc.Get("editor_picker_select-parent"),
                options));
        }

        private void OnSelectParentClicked(ClickEvent evt)
        {
            if (TryResolveSelectableParentId(out var parentId))
            {
                _selection.DeselectAll();
                _selection.Select(parentId);
                return;
            }

            // THE TEMPLATE'S ROOT IS SELECTABLE, so this goes somewhere rather than clearing: an
            // object at a template's top level hangs off Prefab.Root, a real object with its own id.
            // It takes the ordinary Select path - the selection is scope-relative now, so the bridge
            // this used to need (PrefabModeService.RequestSelection) buys nothing here any more.
            if (IsUnparentedInPrefabMode())
            {
                _selection.DeselectAll();
                _selection.Select(ObjectId.PrefabRoot);
            }
        }

        // True (with the concrete id to select) when Object's ParentObjectId refers to something
        // this path can select DIRECTLY. Null and PrefabRoot both fall out of it, for two different
        // reasons now: Null is genuinely no parent, while PrefabRoot names a real object that
        // SelectionService cannot reach - Prefab Mode keeps its own highlight instead, so it is
        // handled by IsUnparentedInPrefabMode below. Camera/LocalPlayer are reserved runtime-only
        // slots with nothing to select in the editor.
        private bool TryResolveSelectableParentId(out ObjectId parentId)
        {
            var raw = Object.ParentObjectId;
            if (raw == ObjectId.Null || raw == ObjectId.PrefabRoot || raw == ObjectId.Camera ||
                raw == ObjectId.LocalPlayer)
            {
                parentId = ObjectId.Null;
                return false;
            }

            parentId = raw;
            return true;
        }

        // The bound object is a template-scoped, top-level object - parented to Prefab.Root, whether
        // it says so or leaves the reference unset - while Prefab Mode is editing that same template.
        // The one case where "Select Parent" has a target that SelectionService cannot select.
        private bool IsUnparentedInPrefabMode()
        {
            return GameData.ActivePrefabId != null
                   && (Object.ParentObjectId == ObjectId.Null || Object.ParentObjectId == ObjectId.PrefabRoot);
        }

        private void OnParentPicked(ObjectId newParentId)
        {
            ExecuteForAll<OpLevelObjectParent>((operation, obj) =>
            {
                // Reparenting an object onto itself is the one no-op a multi-selection can actually
                // produce, by picking a parent that is itself part of the selection.
                if (obj.ObjectId == newParentId || obj.ParentObjectId == newParentId) return false;
                operation.Init(obj.ObjectId, newParentId);
                return true;
            });
        }

        // THE RESERVED PARENTS CARRY THEIR ID TOO, exactly as a real one does. They are objects with
        // stable ids (-1, -2, -3), and printing an ordinary parent as "Name (7)" while the camera
        // read as a bare word made them look like a different KIND of thing rather than three
        // objects the format reserves. No Parent is the one without a number, because Null is the
        // absence of an id rather than an id of its own.
        //
        // The names come from the picker's own option keys, so the button and the window that
        // filled it read the same in every language.
        private string GetParentText()
        {
            var parentId = Object.ParentObjectId;

            // READ AS THE ROOT, not as "no parent" - the button has to say what the object is
            // actually attached to, and inside a template an unset reference is attached to the
            // root. Same collapse the picker makes, so the button and the window agree.
            if (parentId == ObjectId.Null && GameData.ActivePrefabId != null)
                parentId = ObjectId.PrefabRoot;

            if (parentId == ObjectId.Null) return Loc.Get("editor_inspector-parent_btn");
            if (parentId == ObjectId.PrefabRoot) return Reserved("editor_search-option_prefab-root");
            if (parentId == ObjectId.Camera) return Reserved("editor_search-option_camera");
            if (parentId == ObjectId.LocalPlayer) return Reserved("editor_search-option_local-player");

            return GameData.ActiveObjectScope.Objects.TryGetValue(parentId, out var parentObj)
                ? $"{parentObj.Name} ({parentObj.ObjectId})"
                // Not in this scope - the id is all there is to name it by.
                : Loc.Get("editor_inspector_parent-id", parentId.ToString());

            string Reserved(string key) => $"{Loc.Get(key)} ({parentId})";
        }

        private void OnDeleteClicked(ClickEvent evt)
        {
            // Deselect BEFORE executing, same ordering and same reason as DeleteSelectionService:
            // AnyApplied fires synchronously and SelectionService.ReaffirmSelection re-emits OnAdd
            // for whatever is still selected, which would be objects the delete just removed.
            var targets = new List<RectObject>(Objects);
            var ids = new List<ObjectId>(ObjectIds);
            foreach (var id in ids) _selection.Deselect(id);

            Editor.ExecuteForEach<OpLevelDeleteObject, RectObject>(OperationPool, GameData, targets,
                (operation, obj) => operation.Init(obj.ObjectId));
        }

        private UniTask OnNameChanged(ChangeEvent<string> evt, CancellationToken token)
        {
            var value = _objectName.value;
            ExecuteForAll<OpLevelObjectName>((operation, obj) =>
            {
                if (obj.Name == value) return false;
                operation.Init(obj.ObjectId, value);
                return true;
            });
            return UniTask.CompletedTask;
        }

        // No clamping here: FrameSpan cannot represent an illegal lifetime in the first place,
        // and OpLevelObjectSpan fits the result into the parent object. Going past the level's
        // own end stays deliberately allowed for a root object.
        // Absolute, not relative: the field the author typed is what every target gets. Shifting a
        // whole selection by a delta is the timeline drag's job (OpLevelObjectMove), and folding the
        // two into one control would make the same number mean two different things.
        private void OnSpanChanged(FrameSpan span)
        {
            ExecuteForAll<OpLevelObjectSpan>((operation, obj) =>
            {
                if (obj.Span.Equals(span)) return false;
                operation.Init(obj.ObjectId, span);
                return true;
            });
        }

        // NOT ExecuteForAll, unlike every handler around it: this writes a RESOURCE-level field on
        // the template, not a field on each selected object, so there is exactly one target however
        // many objects are bound (and the row is hidden unless the root is the only one).
        private UniTask OnRootLengthChanged(ChangeEvent<int> evt, CancellationToken token)
        {
            if (_prefabModeService.ActivePrefab is not { } prefab) return UniTask.CompletedTask;

            var value = ValueFieldClamp.Apply(_rootLength, FrameDurationRange, "Prefab.Root.Span");
            if (value == prefab.Root.Span.FrameDuration) return UniTask.CompletedTask;

            _levelPrefabs.SetFrameDuration(prefab.PrefabId, value);
            return UniTask.CompletedTask;
        }

        private UniTask OnLayerChanged(ChangeEvent<int> evt, CancellationToken token)
        {
            var value = ValueFieldClamp.Apply(_layer, LayerRange, "Object.Layer");
            ExecuteForAll<OpLevelObjectLayer>((operation, obj) =>
            {
                if (obj.Layer == value) return false;
                operation.Init(obj.ObjectId, value);
                return true;
            });
            return UniTask.CompletedTask;
        }

        private void RefreshActive()
        {
            var agrees = MixedValue.TryGetCommon(Objects, o => o.Active, out var common);
            MixedValueUI.Write(_active, !agrees, common);
        }
    }
}