using System;
using BH.SDK.Models;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Models;
using BH.Services.Root.Services;
using BH.Services.Shared;
using UniRx;

namespace BH.Services.GameEditor.Services
{
    // WHO OWNS "WHAT IS FOLDED", for both surfaces that ask. It used to be a private field on
    // FrameHierarchyView, which was correct while the tree was the only thing that folded; the
    // level timeline folds now too (TimelineCollapseRules), and two surfaces reading one author
    // gesture cannot each keep their own copy of the answer.
    //
    // TWO INSTANCES, NOT ONE, AND THE SETTING DECIDES WHICH IS HANDED OUT. The initial MODES
    // disagree on purpose: the hierarchy opens COLLAPSED (a deep tree opened whole is unreadable,
    // and the author unfolds their way in), the timeline opens EXPANDED (folding there removes
    // rows, and a surface that starts by hiding most of the level explains nothing). With
    // GameEditorSettings.Interface.SyncTimelineExpansion on, the timeline is handed the HIERARCHY's
    // instance instead - which is also what makes "both surfaces on one rung" fall out with no
    // second mode to keep in step.
    //
    // THE PARTIAL MASK IS PULLED, NOT PUSHED. Each instance is handed a delegate reading
    // Interface.ExpansionMask, so an author editing it in the settings screen changes what an
    // already-open editor window shows with no further press and with nothing here to keep in
    // step. What this service does owe the change is INVALIDATION: an exception means "this node
    // disagrees with its kind's base", so a moved bit silently inverts every exception on a node
    // of that kind, and only the instances actually sitting on the middle rung are affected - the
    // two ends resolve to All and None whatever the mask says, and clearing them would throw away
    // an author's folds for nothing.
    //
    // THE SCOPES ARE SEPARATE, and that is a correctness rule rather than tidiness. A template
    // numbers its own objects from one, exactly as the level does (Prefab.ObjectIdCounter), so an
    // ObjectId means a different object depending on which scope is active - sharing one exception
    // set between them folds unrelated rows on entering Prefab Mode. The template's pair is reset
    // whenever the active PrefabId changes, resolved lazily off GameData rather than pushed by
    // PrefabModeService: this service sits below it and must not be reachable from it.
    //
    // It is SESSION state, like everything else of its kind here: nothing is written to a level, to
    // settings or to disk, and a level load clears it. An id whose object has been deleted keeps
    // its entry until then - it costs one hash entry and answers nobody.
    //
    // FLIPPING THE SETTING CLEARS EVERYTHING, and it has to. Which instance Timeline hands out is
    // resolved on READ, so the swap itself is silent: the two surfaces went on drawing their old
    // rows until some unrelated edit happened to rebuild them, and the timeline then inherited a
    // set of exceptions collected against the OTHER default - the hierarchy opens collapsed and
    // the timeline expanded, so the same exception set means the opposite thing on each side.
    // Resetting both scopes to their own defaults is the only state in which the two agree, and
    // the Notify that goes with it is what makes the change visible at the moment it is made.
    public sealed class ExpansionService : IDisposable
    {
        private readonly GameData _gameData;

        private readonly HierarchyExpansion _levelHierarchy;
        private readonly HierarchyExpansion _levelTimeline;
        private readonly HierarchyExpansion _prefabHierarchy;
        private readonly HierarchyExpansion _prefabTimeline;

        /// <summary> Which template the prefab-scoped pair currently describes. Null = they
        /// describe nothing yet. </summary>
        private PrefabId? _prefabScope;

        /// <summary> What <see cref="Synced"/> answered last time the settings were saved - the
        /// setting is a field rather than an event, so the flip is detected by comparing. </summary>
        private bool _synced;

        /// <summary> What <see cref="PartialMask"/> answered then, compared for the same reason and
        /// acted on differently - a moved mask invalidates exceptions rather than resetting a
        /// surface. </summary>
        private ObjectTypeMask _mask;

        /// <summary> The two starting rungs as they last read. Compared, not assumed, exactly as
        /// the pair above is - every save arrives here whatever it changed. </summary>
        private ExpansionMode _hierarchyRung;

        private ExpansionMode _timelineRung;

        private readonly Subject<Unit> _changed = new();
        private readonly CompositeDisposable _disposables = new(4);

        /// <summary> Something folded or unfolded. Both surfaces rebuild on it, including the one
        /// that caused it - a timeline rebuild is a full rebuild either way. </summary>
        public IObservable<Unit> Changed => _changed;

        public ExpansionService(GameData gameData, PlayerService playerService)
        {
            _gameData = gameData;
            _synced = Synced;
            _mask = PartialMask;
            _hierarchyRung = HierarchyRung;
            _timelineRung = TimelineRung;

            _levelHierarchy = new HierarchyExpansion(() => PartialMask, () => HierarchyRung);
            _levelTimeline = new HierarchyExpansion(() => PartialMask, () => TimelineRung);
            _prefabHierarchy = new HierarchyExpansion(() => PartialMask, () => HierarchyRung);
            _prefabTimeline = new HierarchyExpansion(() => PartialMask, () => TimelineRung);

            playerService.LevelInitialized.Subscribe(_ => Clear()).AddTo(_disposables);
            _gameData.OnSettingsChanged += OnSettingsChanged;
        }

        /// <summary> Whether the two surfaces share one answer. </summary>
        public bool Synced => _gameData.Settings.GameEditor.Interface.SyncTimelineExpansion;

        /// <summary> Which kinds the middle rung of the fold button shows unfolded. </summary>
        public ObjectTypeMask PartialMask => _gameData.Settings.GameEditor.Interface.ExpansionMask;

        /// <summary> The rung the frame hierarchy opens a level at. </summary>
        public ExpansionMode HierarchyRung => _gameData.Settings.GameEditor.Interface.HierarchyExpansion;

        /// <summary> The rung the object timelines open a level at. </summary>
        public ExpansionMode TimelineRung => _gameData.Settings.GameEditor.Interface.TimelineExpansion;

        /// <summary> What the frame hierarchy folds by. </summary>
        public HierarchyExpansion Hierarchy
        {
            get
            {
                SyncScope();
                return _gameData.ActivePrefabId == null ? _levelHierarchy : _prefabHierarchy;
            }
        }

        /// <summary> What the object timelines fold by - the hierarchy's own answer while the
        /// surfaces are synced. </summary>
        public HierarchyExpansion Timeline
        {
            get
            {
                if (Synced) return Hierarchy;

                SyncScope();
                return _gameData.ActivePrefabId == null ? _levelTimeline : _prefabTimeline;
            }
        }

        // THE LEVEL'S OWN PAIR, ASKED FOR BY NAME, and the two accessors above cannot serve it.
        // Those resolve the scope off GameData.ActivePrefabId on READ, which is right for a
        // surface whose CONTENT follows the active scope - the two that do not are the level
        // timeline and the frame hierarchy, which go on drawing Level.Game while a template is
        // open. Asking the scope-resolving accessor there folded the LEVEL with the TEMPLATE's
        // state, whose exceptions are ids of a different scope entirely and whose rung is a
        // fresh one - which is what left a placement's children drawn after leaving Prefab Mode.

        /// <summary> What the level timeline folds by - the level's own answer, whatever scope is
        /// active, and the hierarchy's while the surfaces are synced. </summary>
        public HierarchyExpansion LevelTimeline => Synced ? _levelHierarchy : _levelTimeline;

        /// <summary> Report that one of the above was written to. The writer raises this rather
        /// than the model doing it: an Expand All is one notification, not one per row. </summary>
        public void Notify() => _changed.OnNext(Unit.Default);

        /// <summary> Back to a fresh level - every scope, both surfaces. </summary>
        public void Clear()
        {
            _levelHierarchy.Clear();
            _levelTimeline.Clear();
            ClearPrefabScope();
            _prefabScope = null;
            Notify();
        }

        public void Dispose()
        {
            _gameData.OnSettingsChanged -= OnSettingsChanged;
            _disposables.Dispose();
            _changed.Dispose();
        }

        // Every save reaches here, whatever it changed, so the flip is compared rather than
        // assumed - Clear is a real reset of both surfaces and must not fire on a volume slider.
        private void OnSettingsChanged(UserSettings settings)
        {
            var synced = settings.GameEditor.Interface.SyncTimelineExpansion;
            var mask = settings.GameEditor.Interface.ExpansionMask;
            var hierarchyRung = settings.GameEditor.Interface.HierarchyExpansion;
            var timelineRung = settings.GameEditor.Interface.TimelineExpansion;

            // A moved STARTING rung resets the same way a flipped sync does, and for the same
            // reason: the rung is read by Clear alone, so without this the change would first be
            // seen at the next level load and an author moving the dropdown would watch nothing
            // happen. Clear puts every scope on its own new rung at the moment it is chosen.
            if (synced != _synced || hierarchyRung != _hierarchyRung || timelineRung != _timelineRung)
            {
                _synced = synced;
                _mask = mask;
                _hierarchyRung = hierarchyRung;
                _timelineRung = timelineRung;
                Clear();
                return;
            }

            if (mask == _mask) return;

            _mask = mask;

            // The Notify is unconditional and the exception reset is not: the mask is resolved on
            // READ, so every surface is already drawing the new answer and only needs telling to
            // rebuild, while an instance on an end rung never consulted the mask at all.
            ResetPartialExceptions();
            Notify();
        }

        private void ResetPartialExceptions()
        {
            ResetIfPartial(_levelHierarchy);
            ResetIfPartial(_levelTimeline);
            ResetIfPartial(_prefabHierarchy);
            ResetIfPartial(_prefabTimeline);
        }

        private static void ResetIfPartial(HierarchyExpansion expansion)
        {
            if (expansion.Mode == ExpansionMode.Partial) expansion.ResetExceptions();
        }

        // Resolved on read rather than on a ModeChanged event, so nothing above this service has to
        // remember to tell it. Entering a template, leaving it and entering a DIFFERENT one all
        // reach here as a changed ActivePrefabId; leaving to the level scope keeps the pair, since
        // re-entering the same template is the common gesture and its folds are still about the
        // same objects.
        private void SyncScope()
        {
            var active = _gameData.ActivePrefabId;
            if (active == null) return;
            if (_prefabScope != null && _prefabScope.Value == active.Value) return;

            ClearPrefabScope();
            _prefabScope = active;
        }

        private void ClearPrefabScope()
        {
            _prefabHierarchy.Clear();
            _prefabTimeline.Clear();
        }
    }
}
