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
using BH.Services.Shared;
using BH.Shared.Extensions;
using SimpleUITK;
using UniRx;
using Unity.Collections;
using UnityEngine.UIElements;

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
    // differently.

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

        private readonly ScrollView _list;
        private readonly ScrollView _parameters;
        private readonly Label _title;
        private readonly Label _estimate;
        private readonly IntegerField _startFrame;
        private readonly IntegerField _endFrame;
        private readonly IntegerField _layer;
        private readonly IntegerField _seed;
        private readonly Toggle _group;
        private readonly Toggle _splitLayers;
        private readonly Button _run;
        private readonly Button _reset;
        private readonly Button _cancel;
        private readonly Button _close;

        private readonly Dictionary<string, object> _parametersByKey = new();
        private readonly List<IScopeGenerator> _listed = new();
        private readonly CompositeDisposable _disposables = new(16);

        private IScopeGenerator _current;
        private string _currentKey;
        private GeneratorForm _form;
        private string _externalSummary;

        public GeneratorsView(GameData gameData, PlayData playData, SelectionService selection,
            LevelEditor editor, OperationPool operationPool, GeneratorFormBuilder formBuilder,
            GeneratorExternalInputsService externalInputs, VisualElement root) : base(root)
        {
            _gameData = gameData;
            _playData = playData;
            _selection = selection;
            _editor = editor;
            _operationPool = operationPool;
            _formBuilder = formBuilder;
            _externalInputs = externalInputs;

            _list = Root.Q<ScrollView>("generators-list");
            _parameters = Root.Q<ScrollView>("generators-parameters");
            _title = Root.Q<Label>("generators-title");
            _estimate = Root.Q<Label>("generators-estimate");
            _startFrame = Root.Q<IntegerField>("generators-start-frame");
            _endFrame = Root.Q<IntegerField>("generators-end-frame");
            _layer = Root.Q<IntegerField>("generators-layer");
            _seed = Root.Q<IntegerField>("generators-seed");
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

            _startFrame.isDelayed = true;
            _endFrame.isDelayed = true;
            _layer.isDelayed = true;
            _seed.isDelayed = true;

            _startFrame.SubscribeCallbackValue<int>(_ => ClampContext(clampEndToStart: true)).AddTo(_disposables);
            _endFrame.SubscribeCallbackValue<int>(_ => ClampContext(clampEndToStart: false)).AddTo(_disposables);
            _layer.SubscribeCallbackValue<int>(_ => ClampContext(clampEndToStart: false)).AddTo(_disposables);
            _seed.SubscribeCallbackValue<int>(_ => RefreshEstimate()).AddTo(_disposables);
            _group.SubscribeCallbackValue<bool>(_ => RefreshEstimate()).AddTo(_disposables);
            _splitLayers.SubscribeCallbackValue<bool>(_ => RefreshEstimate()).AddTo(_disposables);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _form?.Dispose();
            _form = null;
            _disposables.Dispose();
        }

        // The list and the form are rebuilt on every Open, so nothing is kept alive while closed
        // except what the author typed: their parameters, and which generator they were on (Generate
        // closes the modal, and reopening onto a different generator would look like a reset).
        protected override void HideImpl()
        {
            base.HideImpl();
            _currentKey = _current?.NameKey;
            ClearForm();
            _list.Clear();
            _listed.Clear();
            _current = null;
        }

        /// <summary> Opens the modal, seeded from the current playhead and level. </summary>
        public void Open()
        {
            if (!_gameData.ValidLevel) return;

            var framerate = _gameData.Level.Settings.Framerate;
            _startFrame.SetValueWithoutNotify(_playData.frameLevel);
            _endFrame.SetValueWithoutNotify(_playData.frameLevel + framerate);
            _layer.SetValueWithoutNotify(ValueRules.DefaultLayer);
            _seed.SetValueWithoutNotify(0);
            ClampContext(clampEndToStart: false, refresh: false);

            RebuildList();
            Show();
        }

        // The window is bounded by the timeline it writes into, not by whatever the author types: a
        // generator handed an out-of-range window writes objects the format itself rejects
        // (RuleLevelFrame), and the failure would only surface later, as a level that won't validate.
        // FrameLength is a COUNT, so the last legal frame is one below it. Inside Prefab Mode the
        // bound is the template's own FrameLength - that is the timeline being edited there.
        //
        // Which end gives way depends on which end was just typed: editing Start pushes End along
        // (the author is moving the window), editing End pulls it back to Start (the author is
        // resizing it) - either way the two never cross.
        private void ClampContext(bool clampEndToStart, bool refresh = true)
        {
            if (!_gameData.ValidLevel) return;

            var maxFrame = ActiveFrameLength() - 1;
            if (maxFrame < 0) maxFrame = 0;

            var start = Math.Clamp(_startFrame.value, 0, maxFrame);
            var end = Math.Clamp(_endFrame.value, 0, maxFrame);
            if (clampEndToStart) end = Math.Max(end, start);
            else start = Math.Min(start, end);

            var layer = Math.Clamp(_layer.value, ValueRules.MinLayer, ValueRules.MaxLayer);

            _startFrame.SetValueWithoutNotify(start);
            _endFrame.SetValueWithoutNotify(end);
            _layer.SetValueWithoutNotify(layer);

            if (refresh) RefreshEstimate();
        }

        private int ActiveFrameLength()
            => _gameData.ActiveObjectScope is Prefab prefab
                ? prefab.FrameLength
                : _gameData.Level.Settings.FrameLength;

        private void RebuildList()
        {
            _list.Clear();
            _listed.Clear();

            AddSection(GeneratorKind.Content, "Content");
            AddSection(GeneratorKind.Modifier, "Modifiers");

            if (_listed.Count == 0)
            {
                ClearForm();
                _current = null;
                _title.text = "No generators available";
                RefreshEstimate();
                return;
            }

            Select(FindListed(_currentKey) ?? _listed[0]);
        }

        private void AddSection(GeneratorKind kind, string header)
        {
            var any = false;
            foreach (var generator in GeneratorRegistry.OfKind(kind))
            {
                if (generator is not IScopeGenerator scoped) continue;

                if (!any)
                {
                    var headerLabel = new Label(header);
                    headerLabel.AddToClassList("text1");
                    _list.Add(headerLabel);
                    any = true;
                }

                var button = new Button { text = GeneratorTextService.GeneratorLabel(generator) };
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

        private void Select(IScopeGenerator generator)
        {
            ClearForm();
            _current = generator;
            _title.text = GeneratorTextService.GeneratorLabel(generator);

            if (!_parametersByKey.TryGetValue(generator.NameKey, out var parameters))
            {
                parameters = generator.CreateDefaultParameters();
                _parametersByKey[generator.NameKey] = parameters;
            }

            var creates = generator.Kind == GeneratorKind.Content;
            _group.SetEnabled(creates);
            _splitLayers.SetEnabled(creates);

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
                _estimate.text = $"{cost} - over the {LevelRules.MaxObjects} object limit";
                _run.SetEnabled(false);
                return;
            }

            // A run that would add nothing is refused with the reason, not offered as a Generate that
            // silently does nothing. This is what "gen_beat_flash doesn't work" actually looks like:
            // it drives off the level's MARKERS, and a level whose only marker sits outside the
            // window has no beats to flash on - the generator is right to produce nothing, but the
            // author needs to be told that rather than left pressing a button.
            if (cost.Objects == 0 && cost.Keyframes == 0 && cost.Resources == 0)
            {
                _estimate.text = EmptyRunReason();
                _run.SetEnabled(false);
                return;
            }

            _estimate.text = _externalSummary == null ? cost.ToString() : $"{cost} - from {_externalSummary}";
            _run.SetEnabled(true);
        }

        private string EmptyRunReason()
        {
            if (!GeneratorExternalInputsService.NeedsExternalInput(_current))
                return "Nothing to generate with these parameters";

            return _externalSummary == null
                ? "No input data - pick a texture/track, or place markers on the beat"
                : $"Nothing inside this frame range - from {_externalSummary}";
        }

        /// <summary> False plus a human-readable reason when the current generator can't run. </summary>
        private bool CanRun(out string reason)
        {
            reason = null;

            if (_current.Requirements.HasFlag(GeneratorRequirements.LevelScope) && _gameData.ActivePrefabId != null)
            {
                reason = "Needs level scope - not available in Prefab Mode";
                return false;
            }
            if (_current.Requirements.HasFlag(GeneratorRequirements.Selection) && _selection.SelectedCount == 0)
            {
                reason = "Needs a selection";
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
                return new GeneratorContext(level, _startFrame.value, _endFrame.value,
                    GeneratedParentId(), _layer.value, (uint)_seed.value, selection, GroupName(),
                    SplitLayers());

            return new GeneratorContext(scope, (IObjectIdCounter)scope,
                level.Settings, level.Resources, _startFrame.value, _endFrame.value,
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
            return GeneratorTextService.GeneratorLabel(_current);
        }

        private bool SplitLayers()
            => _current != null && _splitLayers.value && _current.Kind == GeneratorKind.Content;

        private void Run()
        {
            if (_current == null || !_gameData.ValidLevel) return;
            if (!CanRun(out _)) return;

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
