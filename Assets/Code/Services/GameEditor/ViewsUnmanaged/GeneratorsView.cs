using System;
using System.Collections.Generic;
using BH.GameEditor;
using BH.GameEditor.Operations;
using BH.GameEditor.Services;
using BH.SDK.Generators;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Utils;
using BH.Services.Root.Models;
using BH.Shared.Localization;
using BH.Services.Shared;
using BH.Shared.Extensions;
using SimpleUITK;
using UniRx;
using Unity.Collections;
using UnityEngine.UIElements;
using BH.Services.Shared.Elements;
using BH.Services.Shared.ViewsUnmanaged;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    // The one screen every Content/Modifier generator shares. Nothing here knows any generator by
    // name: the list comes from GeneratorRegistry, the form from GeneratorFormBuilder, the labels
    // from the generator's own NameKey. A new generator appears here by existing.
    //
    // Parameters are kept per generator for the lifetime of the modal, so switching to another
    // generator and back doesn't silently discard what the author typed. Reset is the explicit way
    // back to defaults.
    //
    // The context block (start/end frame, layer, seed) is deliberately NOT part of any generator's
    // own parameters: every generator needs those four, and duplicating them into each parameters
    // class would be four fields of boilerplate per generator plus four chances to name them
    // differently. "Whole Level" belongs to the same block for the same reason - it is a statement
    // about the window, not about any one generator, and mod_content_remover only reads a window.

    /// <summary> Modal host for Content/Modifier generators: pick one, fill its auto-built form,
    /// see what it will cost, run it as a single undoable step. </summary>
    public class GeneratorsView : View
    {
        private readonly GameData _gameData;
        private readonly PlayData _playData;
        private readonly SelectionService _selection;
        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GeneratorFormBuilder _formBuilder;
        private readonly GeneratorExternalInputsService _externalInputs;
        private readonly DangerousActionView _dangerousAction;
        private readonly ILocalizedText _loc;

        private readonly ScrollView _list;
        private readonly ScrollView _parameters;
        private readonly Label _title;
        private readonly HintWindowButton _titleHint;
        private readonly Label _estimate;
        private readonly Toggle _wholeLevel;
        private readonly IntegerField _startFrame;
        private readonly IntegerField _endFrame;
        private readonly Toggle _startAnchor;
        private readonly Toggle _endAnchor;

        // What each anchor threw away when it was ticked, so unticking puts the window back. Same
        // shape and same lifetime as FrameSpanView's - forgotten on Open, since the window is seeded
        // from the playhead every time the modal opens.
        private int _pendingStart;
        private bool _hasPendingStart;
        private int _pendingEnd;
        private bool _hasPendingEnd;
        private readonly IntegerField _layer;
        private readonly IntegerField _seed;
        private readonly Button _seedRandom;
        private readonly Toggle _group;
        private readonly Toggle _splitLayers;
        private readonly Button _run;
        private readonly Button _reset;
        private readonly Button _cancel;
        private readonly Button _close;

        private readonly Dictionary<string, object> _parametersByKey = new();
        private readonly List<IScopeGenerator> _listed = new();
        private readonly KeybindingsService _keybindings;
        private IDisposable _cancelDisposable;

        private readonly CompositeDisposable _disposables = new(16);

        private IScopeGenerator _current;
        private string _currentKey;
        private GeneratorForm _form;
        private string _externalSummary;

        public GeneratorsView(GameData gameData, PlayData playData, SelectionService selection,
            LevelEditor editor, OperationPool operationPool, GeneratorFormBuilder formBuilder,
            GeneratorExternalInputsService externalInputs, DangerousActionView dangerousAction,
            ILocalizedText loc, VisualElement root, KeybindingsService keybindings) : base(root)
        {
            _keybindings = keybindings;
            _loc = loc;
            _gameData = gameData;
            _playData = playData;
            _selection = selection;
            _editor = editor;
            _operationPool = operationPool;
            _formBuilder = formBuilder;
            _externalInputs = externalInputs;
            _dangerousAction = dangerousAction;

            _list = Root.Q<ScrollView>("generators-list");
            _parameters = Root.Q<ScrollView>("generators-parameters");
            _title = Root.Q<Label>("generators-title");
            _titleHint = Root.Q<HintWindowButton>("generators-title-hint");
            _estimate = Root.Q<Label>("generators-estimate");
            _wholeLevel = Root.Q<Toggle>("generators-whole-level");
            _startFrame = Root.Q<IntegerField>("generators-start-frame");
            _endFrame = Root.Q<IntegerField>("generators-end-frame");
            _startAnchor = Root.Q<Toggle>("generators-start-anchor");
            _endAnchor = Root.Q<Toggle>("generators-end-anchor");
            _layer = Root.Q<IntegerField>("generators-layer");
            _seed = Root.Q<IntegerField>("generators-seed");
            _seedRandom = Root.Q<Button>("generators-seed-random");
            _group = Root.Q<Toggle>("generators-group");
            _splitLayers = Root.Q<Toggle>("generators-split-layers");
            _run = Root.Q<Button>("generators-run");
            _reset = Root.Q<Button>("generators-reset");
            _cancel = Root.Q<Button>("cancel");
            _close = Root.Q<Button>("close");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _run.SubscribeCallback<ClickEvent>(_ => Run()).AddTo(_disposables);
            _reset.SubscribeCallback<ClickEvent>(_ => ResetParameters()).AddTo(_disposables);
            _cancel.SubscribeCallback<ClickEvent>(_ => Hide()).AddTo(_disposables);
            _close.SubscribeCallback<ClickEvent>(_ => Hide()).AddTo(_disposables);
            Root.SubscribeBackdropClose(Hide).AddTo(_disposables);
            _seedRandom.SubscribeCallback<ClickEvent>(_ => RandomizeSeed()).AddTo(_disposables);

            _startFrame.isDelayed = true;
            _endFrame.isDelayed = true;
            _layer.isDelayed = true;
            _seed.isDelayed = true;

            _wholeLevel.SubscribeCallbackValue<bool>(evt => WriteWholeLevel(evt.newValue)).AddTo(_disposables);
            _startAnchor.SubscribeCallbackValue<bool>(evt => WriteAnchor(start: true, evt.newValue))
                .AddTo(_disposables);
            _endAnchor.SubscribeCallbackValue<bool>(evt => WriteAnchor(start: false, evt.newValue)).AddTo(_disposables);
            _startFrame.SubscribeCallbackValue<int>(_ => WriteFrame(start: true)).AddTo(_disposables);
            _endFrame.SubscribeCallbackValue<int>(_ => WriteFrame(start: false)).AddTo(_disposables);
            _layer.SubscribeCallbackValue<int>(_ => ClampContext(clampEndToStart: false)).AddTo(_disposables);
            _seed.SubscribeCallbackValue<int>(_ => RefreshEstimate()).AddTo(_disposables);
            _group.SubscribeCallbackValue<bool>(_ => RefreshEstimate()).AddTo(_disposables);
            _splitLayers.SubscribeCallbackValue<bool>(_ => RefreshEstimate()).AddTo(_disposables);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _cancelDisposable?.Dispose();
            _form?.Dispose();
            _form = null;
            _disposables.Dispose();
        }

        // A window that stays closed for most of a session, and nothing in it lives on the
        // scheduler - the two conditions Docs/Plans/UI_PANEL_COST_PLAN.md sets for this.
        protected override bool DetachWhenHidden => true;

        // The list and the form are rebuilt on every Open, so nothing is kept alive while closed
        // except what the author typed: their parameters, and which generator they were on (Generate
        // closes the modal, and reopening onto a different generator would look like a reset).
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
            _currentKey = _current?.NameKey;
            ClearForm();
            _list.Clear();
            _listed.Clear();
            _current = null;
        }

        // Routed through _currentKey rather than by selecting after Open: that is the same field the
        // restore-what-you-were-on path reads (see RebuildList), so a key that isn't listed - a
        // generator disabled or renamed - falls back to the usual behaviour instead of throwing.

        /// <summary> Opens the modal already on a named generator, for a host UI pointing at one
        /// (Level Settings' "Open Generator" buttons). </summary>
        public void Open(string nameKey)
        {
            _currentKey = nameKey;
            Open();
        }

        /// <summary> Opens the modal, seeded from the current playhead and level. </summary>
        public void Open()
        {
            if (!_gameData.ValidLevel) return;

            var framerate = _gameData.Level.Settings.Fps;
            _startFrame.SetValueWithoutNotify(_playData.frameLevel);
            _endFrame.SetValueWithoutNotify(_playData.frameLevel + framerate);
            _layer.SetValueWithoutNotify(ValueRules.DefaultLayer);
            _seed.SetValueWithoutNotify(0);
            _startAnchor.SetValueWithoutNotify(false);
            _endAnchor.SetValueWithoutNotify(false);
            _hasPendingStart = false;
            _hasPendingEnd = false;
            ClampContext(clampEndToStart: false, refresh: false);

            RebuildList();
            Show();
        }

        // The window is bounded by the timeline it writes into, not by whatever the author types: a
        // generator handed an out-of-range window writes content the author never sees, either off
        // the left edge (which RuleLevelFrame does report) or past the end they are working to.
        // FrameDuration is a COUNT and the timeline counts frames from one, so the last legal frame
        // IS that count - FrameRules.LastFrameOf spells it. Inside Prefab Mode the
        // bound is the template's own FrameDuration - that is the timeline being edited there.
        //
        // Which end gives way depends on which end was just typed: editing Start pushes End along
        // (the author is moving the window), editing End pulls it back to Start (the author is
        // resizing it) - either way the two never cross.
        //
        // An anchor pins one edge of the window to the timeline's own edge, the same way FrameSpanView
        // pins one edge of a span to its parent's - and with the same rule: the field stays editable,
        // and typing into it wins and unpins that edge. "Whole Level" is not a third mechanism, it is
        // the pair of them: both anchors on. Whichever way it is set, every consumer downstream
        // (CreateContext, Run, the estimate) keeps reading the window off these two fields, and the
        // author sees the numbers the run will actually get instead of trusting a hidden switch.
        private void ClampContext(bool clampEndToStart, bool refresh = true)
        {
            if (!_gameData.ValidLevel) return;

            var maxFrame = FrameRules.LastFrameOf(ActiveFrameDuration());
            if (maxFrame < FrameRules.MinFrame) maxFrame = FrameRules.MinFrame;

            var start = _startAnchor.value
                ? FrameRules.MinFrame
                : Math.Clamp(_startFrame.value, FrameRules.MinFrame, maxFrame);
            var end = _endAnchor.value
                ? maxFrame
                : Math.Clamp(_endFrame.value, FrameRules.MinFrame, maxFrame);

            // An anchored edge wins the crossing check outright: it is where the author pinned it,
            // so the free edge is the one that gives way.
            if (clampEndToStart || _startAnchor.value) end = Math.Max(end, start);
            if (!clampEndToStart || _endAnchor.value) start = Math.Min(start, end);

            var layer = Math.Clamp(_layer.value, ValueRules.MinLayer, ValueRules.MaxLayer);

            _startFrame.SetValueWithoutNotify(start);
            _endFrame.SetValueWithoutNotify(end);
            _layer.SetValueWithoutNotify(layer);
            _wholeLevel.SetValueWithoutNotify(_startAnchor.value && _endAnchor.value);

            if (refresh) RefreshEstimate();
        }

        // Editing an edge clears that edge's own anchor, exactly like FrameSpanView - an anchored
        // field is editable, not read-only, so the author never has to untick before typing.
        private void WriteFrame(bool start)
        {
            var anchor = start ? _startAnchor : _endAnchor;
            if (anchor.value) anchor.SetValueWithoutNotify(false);

            ClampContext(clampEndToStart: start);
        }

        // Ticking captures where the edge was so unticking can put it back; with nothing captured
        // (a fresh Open) unticking leaves the edge exactly where the anchor had put it.
        private void WriteAnchor(bool start, bool enabled)
        {
            CaptureOrRestore(start, enabled);
            ClampContext(clampEndToStart: start);
        }

        // Kept as the one-click shortcut it always was, but it now sets the two anchors rather than
        // owning a state of its own - so the fields it fills stay editable, and editing one leaves
        // the other pinned instead of silently turning the whole thing off.
        //
        // The toggles are written BEFORE the single ClampContext: that pass reads them to decide
        // where each edge goes, so restoring a field first and clamping against a still-ticked anchor
        // would overwrite what was just restored.
        private void WriteWholeLevel(bool enabled)
        {
            CaptureOrRestore(start: true, enabled);
            CaptureOrRestore(start: false, enabled);

            _startAnchor.SetValueWithoutNotify(enabled);
            _endAnchor.SetValueWithoutNotify(enabled);
            ClampContext(clampEndToStart: false);
        }

        private void CaptureOrRestore(bool start, bool enabled)
        {
            if (start)
            {
                if (enabled)
                {
                    _pendingStart = _startFrame.value;
                    _hasPendingStart = true;
                }
                else if (_hasPendingStart) _startFrame.SetValueWithoutNotify(_pendingStart);

                return;
            }

            if (enabled)
            {
                _pendingEnd = _endFrame.value;
                _hasPendingEnd = true;
            }
            else if (_hasPendingEnd) _endFrame.SetValueWithoutNotify(_pendingEnd);
        }

        // Non-negative on purpose: the seed is handed over as a uint anyway (CreateContext/Run cast
        // it), so a negative number would display as one thing and run as another - the author would
        // be reading a seed the run never sees.
        private void RandomizeSeed()
        {
            // Fully qualified: System is in scope here, so a bare Random would be ambiguous.
            _seed.SetValueWithoutNotify(UnityEngine.Random.Range(0, int.MaxValue));
            RefreshEstimate();
        }

        private int ActiveFrameDuration()
            => _gameData.ActiveObjectScope is Prefab prefab
                ? prefab.Root.Span.FrameDuration
                : _gameData.Level.Settings.FrameDuration;

        private void RebuildList()
        {
            _list.Clear();
            _listed.Clear();

            AddSection(GeneratorKind.Content, "editor_generators_content");
            AddSection(GeneratorKind.Modifier, "editor_generators_modifiers");

            if (_listed.Count == 0)
            {
                ClearForm();
                _current = null;
                _title.text = _loc.Get("editor_generators_none-available");
                SetTitleHint(null);
                RefreshEstimate();
                return;
            }

            Select(FindListed(_currentKey) ?? _listed[0]);
        }

        // The two headers are the only text on this screen the table did not already own: everything
        // else here is either bound from the uxml or resolved through GeneratorTextService off a
        // generator's own key. They were literals, so the list read "Content"/"Modifiers" in every
        // language while the rows under them were translated.
        private void AddSection(GeneratorKind kind, string headerKey)
        {
            var any = false;
            foreach (var generator in GeneratorRegistry.OfKind(kind))
            {
                if (generator is not IScopeGenerator scoped) continue;

                if (!any)
                {
                    var headerLabel = new Label(_loc.Get(headerKey));
                    headerLabel.AddToClassList("text1");
                    _list.Add(headerLabel);
                    any = true;
                }

                // No hint on the list row on purpose: picking a generator is what the row is for, and
                // the same generator's hint already sits on the title the moment it is selected.
                // Two `?` for one thing is noise, and the one in the list would be the one that has
                // to compete with the click that selects it.
                var button = new Button { text = GeneratorTextService.GeneratorLabel(generator, _loc) };
                button.AddToClassList("btn1");
                button.clicked += () => Select(scoped);
                _list.Add(button);
                _listed.Add(scoped);
            }
        }

        private IScopeGenerator FindListed(string nameKey)
        {
            if (string.IsNullOrEmpty(nameKey)) return null;
            foreach (var generator in _listed)
                if (generator.NameKey == nameKey)
                    return generator;
            return null;
        }

        // Nothing is selected until the author picks something, and a hint button with no key would
        // report a missing entry the moment it was hovered - so it is hidden rather than left blank.
        private void SetTitleHint(IGenerator generator)
        {
            if (_titleHint == null) return;

            _titleHint.HintKey = generator == null ? null : GeneratorTextService.HintKey(generator);
            _titleHint.style.display = generator == null ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private void Select(IScopeGenerator generator)
        {
            ClearForm();
            _current = generator;
            _title.text = GeneratorTextService.GeneratorLabel(generator, _loc);
            SetTitleHint(generator);

            if (!_parametersByKey.TryGetValue(generator.NameKey, out var parameters))
            {
                parameters = generator.CreateDefaultParameters();
                _parametersByKey[generator.NameKey] = parameters;
            }

            var creates = generator.Kind == GeneratorKind.Content;
            _group.SetEnabled(creates);
            _splitLayers.SetEnabled(creates);

            // Before Build, not only from RefreshEstimate afterwards: a host-filled field that the
            // form renders read-only (the level's current framerate) is read once, when its control
            // is created, so filling it after would leave the author looking at a default.
            _externalInputs.Fill(parameters);

            _form = _formBuilder.Build(generator, parameters, _parameters, RefreshEstimate);
            RefreshEstimate();
        }

        private void ResetParameters()
        {
            if (_current == null) return;
            _parametersByKey.Remove(_current.NameKey);
            Select(_current);
        }

        private void ClearForm()
        {
            _form?.Dispose();
            _form = null;
            _parameters.Clear();
        }

        // Both the estimate and the run/blocked state come off the same context, so they are
        // recomputed together after every edit rather than at click time - an author should see
        // "needs a selection" before pressing Generate, not after.
        private void RefreshEstimate()
        {
            if (_current == null || !_gameData.ValidLevel)
            {
                _estimate.text = string.Empty;
                _run.SetEnabled(false);
                return;
            }

            if (!CanRun(out var reason))
            {
                _estimate.text = reason;
                _run.SetEnabled(false);
                return;
            }

            var parameters = _parametersByKey[_current.NameKey];

            // Re-filled on every refresh, not once on selection: an ExternalAnalysis generator's
            // inputs usually depend on a field the author just edited (which texture, which track),
            // so the estimate has to be computed against data that matches the current form.
            _externalSummary = _externalInputs.Fill(parameters);

            var context = CreateContext();
            var cost = _current.Estimate(context, parameters);

            var total = _gameData.Level.Game.Objects.Count + cost.Objects;
            if (total > LevelRules.MaxObjects)
            {
                _estimate.text = _loc.Get("editor_generators_over-limit", cost.ToString(),
                    LevelRules.MaxObjects);
                _run.SetEnabled(false);
                return;
            }

            // A run that would add nothing is refused with the reason, not offered as a Generate that
            // silently does nothing. This is what "gen_beat_flash doesn't work" actually looks like:
            // it drives off the level's MARKERS, and a level whose only marker sits outside the
            // window has no beats to flash on - the generator is right to produce nothing, but the
            // author needs to be told that rather than left pressing a button.
            //
            // The generator itself says whether an empty estimate is normal (IScopeGenerator
            // .AllowsEmptyRun), rather than this deciding from Kind. Every Modifier edits and deletes
            // what is already there, so Zero is its correct estimate - but so is a Content generator
            // writing something GeneratorCost cannot measure, like gen_capacity_hint's bare advisory
            // field, and keying off Kind alone left that one permanently disabled.
            if (cost.Objects == 0 && cost.Keyframes == 0 && cost.Resources == 0
                && !_current.AllowsEmptyRun)
            {
                _estimate.text = EmptyRunReason();
                _run.SetEnabled(false);
                return;
            }

            _estimate.text = _externalSummary == null
                ? cost.ToString()
                : _loc.Get("editor_generators_estimate-from", cost.ToString(), _externalSummary);
            _run.SetEnabled(true);
        }

        private string EmptyRunReason()
        {
            if (!GeneratorExternalInputsService.NeedsExternalInput(_current))
                return _loc.Get("editor_generators_nothing-to-generate");

            return _externalSummary == null
                ? _loc.Get("editor_generators_no-input")
                : _loc.Get("editor_generators_nothing-in-range", _externalSummary);
        }

        /// <summary> False plus a human-readable reason when the current generator can't run. </summary>
        private bool CanRun(out string reason)
        {
            reason = null;

            if (_current.Requirements.HasFlag(GeneratorRequirements.LevelScope) && _gameData.ActivePrefabId != null)
            {
                reason = _loc.Get("editor_generators_needs-level-scope");
                return false;
            }

            if (_current.Requirements.HasFlag(GeneratorRequirements.Selection) && _selection.SelectedCount == 0)
            {
                reason = _loc.Get("editor_generators_needs-selection");
                return false;
            }

            return true;
        }

        // Mirrors OpRunGenerator.CreateContext, minus the journal: the estimate has to see the same
        // scope the run will, or a Modifier's "one object per selected" count would be wrong inside
        // Prefab Mode.
        private GeneratorContext CreateContext()
        {
            var level = _gameData.Level;
            var scope = _gameData.ActiveObjectScope ?? level.Game;
            var selection = SnapshotSelection();

            if (scope == level.Game)
                return new GeneratorContext(level, FrameSpan.FromBounds(_startFrame.value, _endFrame.value),
                    GeneratedParentId(), _layer.value, (uint)_seed.value, selection, GroupName(),
                    SplitLayers());

            return new GeneratorContext(scope, (IObjectIdCounter)scope,
                level.Settings, level.Resources, FrameSpan.FromBounds(_startFrame.value, _endFrame.value),
                GeneratedParentId(), _layer.value, (uint)_seed.value, selection, GroupName(),
                SplitLayers());
        }

        // Only a Content generator has anything to group - a Modifier creates nothing, so an enabled
        // toggle there would produce one empty container and no children. The name is the
        // generator's own label rather than a field the author fills in: a container called "Radial"
        // is what the hierarchy needs, and one more text field for it is friction, not control.
        private string GroupName()
        {
            if (_current == null || !_group.value) return null;
            if (_current.Kind != GeneratorKind.Content) return null;
            return GeneratorTextService.GeneratorLabel(_current, _loc);
        }

        private bool SplitLayers()
            => _current != null && _splitLayers.value && _current.Kind == GeneratorKind.Content;

        // A dangerous configuration is asked about, not refused: mod_content_remover's two headline
        // uses (Invert on, or a whole-level window) are exactly the ones that delete far more than
        // the window shows, and they are still what the author came for. The check runs against the
        // same context the run will get, so it answers for THESE parameters, not for the generator.
        private void Run()
        {
            if (_current == null || !_gameData.ValidLevel) return;
            if (!CanRun(out _)) return;

            if (_current.IsDangerous(CreateContext(), _parametersByKey[_current.NameKey]))
            {
                _dangerousAction.Open(DangerousMessage(), RunConfirmed);
                return;
            }

            RunConfirmed();
        }

        // One sentence with the generator NAME inside it, so the whole thing is one entry: a
        // translator needs the sentence, not three fragments to reassemble.
        private string DangerousMessage()
            => _loc.Get("editor_generators_dangerous-confirm",
                GeneratorTextService.GeneratorLabel(_current, _loc));

        // Split off Run so the confirmation path and the plain path can't drift: everything below
        // happens identically whether or not a confirmation was shown.
        private void RunConfirmed()
        {
            if (_current == null || !_gameData.ValidLevel) return;

            var before = SnapshotSelection();
            var operation = _operationPool.Get<OpRunGenerator>();
            operation.Init(_current, _parametersByKey[_current.NameKey], _startFrame.value, _endFrame.value,
                GeneratedParentId(), _layer.value, (uint)_seed.value, before, GroupName(), SplitLayers());
            _editor.Execute(operation, _gameData);

            // Selecting what was just generated is a consequence of the run, so it folds into the
            // run's OWN undo step (see LevelEditorOperation.SelectionSnapshotBefore/After) rather
            // than becoming a separate, separately-undoable selection change.
            var created = operation.CreatedIds;
            if (created.Count > 0)
            {
                var after = new ObjectId[created.Count];
                for (var i = 0; i < created.Count; i++) after[i] = created[i];

                operation.SelectionSnapshotBefore = before;
                _selection.DeselectAll();
                foreach (var id in after) _selection.Select(id);
                operation.SelectionSnapshotAfter = after;
            }

            // Closing is part of running: what was generated is now selected in the viewport behind
            // this modal, and leaving it open hides the one thing the author needs to look at to
            // decide whether to undo. Running again is one toolbar click away, with the parameters
            // still there (they outlive the modal, see _parametersByKey).
            Hide();
        }

        private ObjectId[] SnapshotSelection()
        {
            if (_selection.SelectedCount == 0) return Array.Empty<ObjectId>();
            using var ids = _selection.SelectedIds.ToNativeArray(Allocator.Temp);
            return ids.ToArray();
        }

        // Deliberately NOT the selection, unlike EditorView's single-object create. A generator run
        // is a batch, and dropping a batch under whatever happened to be selected inherits that
        // object's transform, layer and lifetime - which reads as the generator having produced the
        // wrong thing. A run parents to the scope root, or to its own container when grouping is on;
        // the selection still matters, as a Modifier's target set (context.Selection).
        private static ObjectId GeneratedParentId() => ObjectId.Null;
    }
}