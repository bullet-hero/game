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
    // Who owns "what is folded" for the hierarchy and the timelines: two instances (SyncTimelineExpansion
    // hands out one), a mask that is PULLED, separate scopes, and a setting flip that clears all. The why of
    // each: Docs/Editor/EDITOR_SERVICES.md.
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

        // The level's own pair, asked for BY NAME: the scope-resolving accessors would fold the LEVEL with
        // the TEMPLATE's state on the level timeline and hierarchy, which keep drawing Level.Game while a
        // template is open.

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

            // A moved STARTING rung resets like a flipped sync: only Clear reads the rung, so it would show
            // at the next load.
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

        // Resolved on read so nothing above has to tell it. Leaving to the level scope keeps the pair:
        // re-entering the same template is the common gesture and its folds still describe the same objects.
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
