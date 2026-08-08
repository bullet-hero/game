using System;
using System.Collections.Generic;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Operations;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Validations;
using BH.SDK.Validations.Graph;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Utils;
using BH.Services.Root.Services;
using BH.Services.Shared;
using UniRx;
using VContainer.Unity;

namespace BH.Services.GameEditor.Services
{
    // The author-facing half of the SDK's rule engine, which until now only ever logged. Two states
    // and nothing in between:
    //
    // - Idle: the level is the level. Nothing here has touched it.
    // - Analyzed: a DRAFT copy of the level and its metadata exists, findings are listed against the
    //   draft, and every repair lands on the draft. The live level is still untouched, so playback,
    //   selection and the undo stack all keep working while the author reads the list. The only ways
    //   out are Save (one undoable operation carrying the whole batch) and Discard (drop the draft).
    //
    // Working on a copy rather than repairing in place and restoring on Discard is what makes that
    // true: a rule repair writes by reflection to an arbitrary property, so "undo it afterwards"
    // would mean snapshotting the level anyway - and doing it live would mean the author watching
    // their level change under them before deciding whether to keep it.
    //
    // A draft goes stale the moment the level moves beneath it, so any operation applied from
    // anywhere else discards the session rather than silently committing findings about a level that
    // no longer exists.

    /// <summary> Runs the SDK rule/graph analysis over a draft copy of the open level, applies
    /// repairs to it, and commits or drops the result. </summary>
    public class LevelRulesService : IInitializable, IDisposable
    {
        public enum State : byte
        {
            Idle = 0,
            Analyzed = 1,
        }

        private readonly GameData _gameData;
        private readonly LevelEditor _levelEditor;
        private readonly OperationPool _operationPool;
        private readonly UserLogger _logger;

        // Constructing a RuleAnalyzer warms a reflection cache over every [RuleContainer] type in the
        // SDK assembly, so it is built once here rather than per analysis.
        private readonly RuleAnalyzer _analyzer = new();
        private readonly RuleFixer _fixer = new();
        private readonly LevelGraphAnalyzer _graphAnalyzer = new();
        private readonly RuleAnalyzerSettings _analyzerSettings = new();
        private readonly RuleFixerSettings _fixerSettings = new();

        private readonly List<RuleIssue> _levelIssues = new();
        private readonly List<RuleIssue> _metaIssues = new();
        private readonly List<GraphIssue> _graphIssues = new();
        private readonly List<RuleIssueEntry> _entries = new();
        private readonly List<RuleFixRecord> _fixes = new();

        private readonly Subject<Unit> _changed = new();
        private readonly CompositeDisposable _disposables = new();

        private Level _draftLevel;
        private LevelMeta _draftMeta;

        public State CurrentState { get; private set; } = State.Idle;
        public IReadOnlyList<RuleIssueEntry> Issues => _entries;
        public IReadOnlyList<RuleFixRecord> Fixes => _fixes;
        public IObservable<Unit> Changed => _changed;

        // Prefab Mode is read off GameData rather than by injecting PrefabModeService, and not only
        // to taste: that service reaches EditorPanelsService, which holds LevelSettingsView, which
        // owns this feature's own view - injecting it closes a dependency cycle VContainer refuses to
        // build. GameData.ActivePrefabId is the state PrefabModeService exists to set, so reading it
        // is the same answer one hop earlier.

        /// <summary> Prefab Mode blocks analysis: GameData.ActiveObjectScope points into
        /// Level.Resources.Prefabs, and committing replaces Resources wholesale, which would leave
        /// that pointer aimed at an object graph nothing else references any more. </summary>
        public bool CanAnalyze => _gameData.ValidLevel && _gameData.MetaInfo.IsValid()
                                                       && _gameData.ActivePrefabId == null;

        public LevelRulesService(GameData gameData, LevelEditor levelEditor, OperationPool operationPool,
            UserLogger logger)
        {
            _gameData = gameData;
            _levelEditor = levelEditor;
            _operationPool = operationPool;
            _logger = logger;
        }

        public void Initialize()
        {
            _levelEditor.AnyApplied.Subscribe(OnOperationApplied).AddTo(_disposables);
        }
        public void Dispose()
        {
            _disposables.Dispose();
            _changed.Dispose();
        }

        /// <summary> Starts a session on a fresh draft, or re-runs the analysis over the draft that
        /// is already open - re-drafting mid-session would throw away every repair made so far. </summary>
        public void Analyze()
        {
            if (CurrentState == State.Analyzed)
            {
                Reanalyze();
                return;
            }
            if (!CanAnalyze) return;

            _draftLevel = _gameData.Level.Copy();
            _draftMeta = _gameData.MetaInfo.Meta.Copy();
            _fixes.Clear();
            CurrentState = State.Analyzed;

            Reanalyze();
        }

        public void Reanalyze()
        {
            if (CurrentState != State.Analyzed) return;

            _levelIssues.Clear();
            _metaIssues.Clear();
            _graphIssues.Clear();

            _levelIssues.AddRange(_analyzer.Analyze(_draftLevel, _analyzerSettings));
            _graphIssues.AddRange(_graphAnalyzer.Analyze(_draftLevel));
            _metaIssues.AddRange(_analyzer.Analyze(_draftMeta, _analyzerSettings));

            RebuildEntries();
            _changed.OnNext(Unit.Default);
        }

        public bool FixOne(int index)
        {
            if (CurrentState != State.Analyzed) return false;
            if (index < 0 || index >= _entries.Count) return false;

            // Always a RuleIssue: a graph finding carries no repair, so its row is never CanFix.
            var entry = _entries[index];
            if (!entry.CanFix) return false;

            entry.Issue.ApplyFix();
            Record(entry.NameKey, entry.Root, entry.Path, entry.Value,
                RuleIssueFormatter.FormatIssueValue(entry.Issue));

            Reanalyze();
            return true;
        }

        /// <summary> Repairs everything repairable, re-analyzing between passes because a repair can
        /// expose a violation that did not exist before it. Stops when a pass reports the same number
        /// of findings it started with - either everything left is unfixable by design, or the rules
        /// disagree with each other and grinding further would not converge. </summary>
        public int FixAll()
        {
            if (CurrentState != State.Analyzed) return 0;

            var applied = 0;
            for (var pass = 0; pass < _fixerSettings.maxPasses; pass++)
            {
                var before = _entries.Count;
                var fixedNow = FixPass(_levelIssues, RuleRoot.Level) + FixPass(_metaIssues, RuleRoot.Meta);
                if (fixedNow == 0) break;

                applied += fixedNow;
                Reanalyze();
                if (_entries.Count >= before) break;
            }
            return applied;
        }

        public void Save()
        {
            if (CurrentState != State.Analyzed) return;
            if (!_gameData.ValidLevel || !_gameData.MetaInfo.IsValid())
            {
                _logger.Warn("Rules: no level is open any more, the analysis was dropped");
                Discard();
                return;
            }

            var beforeLevel = _gameData.Level.Copy();
            var beforeMeta = _gameData.MetaInfo.Meta.Copy();
            var afterLevel = _draftLevel;

            var operation = _operationPool.Get<OpLevelFixRules>();
            operation.Init(beforeLevel, afterLevel, beforeMeta, _draftMeta);
            _levelEditor.Execute(operation, _gameData);

            WarnOnResourceDrift(beforeLevel, afterLevel);
            _logger.Info($"Rules: applied {_fixes.Count} fix(es) to the level");

            Reset();
        }

        public void Discard()
        {
            if (CurrentState != State.Analyzed) return;
            Reset();
        }

        private void Reset()
        {
            CurrentState = State.Idle;
            _draftLevel = null;
            _draftMeta = null;

            _levelIssues.Clear();
            _metaIssues.Clear();
            _graphIssues.Clear();
            _entries.Clear();
            _fixes.Clear();

            _changed.OnNext(Unit.Default);
        }

        private void RebuildEntries()
        {
            _entries.Clear();
            foreach (var issue in _levelIssues) _entries.Add(RuleIssueFormatter.BuildEntry(issue, RuleRoot.Level));
            foreach (var issue in _graphIssues) _entries.Add(RuleIssueFormatter.BuildEntry(issue));
            foreach (var issue in _metaIssues) _entries.Add(RuleIssueFormatter.BuildEntry(issue, RuleRoot.Meta));
        }

        // One root at a time, in the order the analyzer reported it: RuleFixer walks its list
        // backwards on purpose (a repair can invalidate the deeper findings below it), which only
        // means anything if the list is still in trace order.
        private int FixPass(List<RuleIssue> issues, RuleRoot root)
        {
            var fixable = new List<RuleIssue>(issues.Count);
            foreach (var issue in issues)
            {
                if (issue.Rule.HasFix) fixable.Add(issue);
            }
            if (fixable.Count == 0) return 0;

            var records = new List<RuleFixRecord>(fixable.Count);
            foreach (var issue in fixable)
            {
                records.Add(new RuleFixRecord(issue.Rule.RuleNameKey, root, issue.GetPath(),
                    RuleIssueFormatter.FormatIssueValue(issue), string.Empty));
            }

            _fixer.Fix(fixable, _fixerSettings);

            for (var i = 0; i < fixable.Count; i++)
            {
                var record = records[i];
                Record(record.NameKey, record.Root, record.Path, record.ValueBefore,
                    RuleIssueFormatter.FormatIssueValue(fixable[i]));
            }
            return fixable.Count;
        }

        // A rule whose repair leaves the value exactly as it was did not fix anything the author can
        // see - RuleReferenceExists-style no-op fixes and rules whose bound already equals the
        // current value both land here - so it stays out of the journal rather than padding it.
        private void Record(string nameKey, RuleRoot root, string path, string before, string after)
        {
            if (before == after) return;
            _fixes.Add(new RuleFixRecord(nameKey, root, path, before, after));
        }

        // See OpLevelFixRules' "known limit": the operation swaps the model and LevelState but not
        // RegistryManager's resource id maps. Nothing in the rule set adds or removes a resource, so
        // the id sets normally match exactly; when they do not, the registry is now keyed on ids the
        // level no longer uses and only a reload can put that right.
        private void WarnOnResourceDrift(Level before, Level after)
        {
            if (SameKeys(before.Resources.Textures, after.Resources.Textures)
                && SameKeys(before.Resources.Fonts, after.Resources.Fonts)
                && SameKeys(before.Resources.Audios, after.Resources.Audios)) return;

            _logger.Warn("Rules: resource ids changed while fixing, reload the level so textures, "
                         + "fonts and audio resolve against the new ids");
        }

        private static bool SameKeys<TKey, TValue>(Dictionary<TKey, TValue> left, Dictionary<TKey, TValue> right)
        {
            if (left.Count != right.Count) return false;
            foreach (var pair in left)
            {
                if (!right.ContainsKey(pair.Key)) return false;
            }
            return true;
        }

        private void OnOperationApplied(LevelEditorOperation operation)
        {
            if (CurrentState != State.Analyzed) return;
            if (operation is OpLevelFixRules) return;

            _logger.Info("Rules: the level changed, the analysis was discarded");
            Reset();
        }
    }
}
