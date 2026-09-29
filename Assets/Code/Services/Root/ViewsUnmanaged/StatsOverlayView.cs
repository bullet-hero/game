using System;
using System.Text;
using BH.Core.Utils;
using BH.GamePlayer;
using BH.SDK.Models;
using BH.SDK.Utils;
using BH.Services.Shared;
using BH.Shared.Profiling;
using BH.Shared.Utils;
using SimpleUITK;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.Root.ViewsUnmanaged
{
    // EVERY STRING IN THIS FILE IS DELIBERATELY ENGLISH, and it is the one overlay that stays so.
    // This is a diagnostics readout - frame times, instance counts, GC heap - read while reproducing
    // a stutter and pasted into a bug report, where an English label is what makes the numbers
    // comparable between the author, a tester and a device log. Nothing here is a sentence a player
    // is meant to read, and translating it would make two reports of the same problem unmatchable.

    // Registered once, in RootChildLifetimeScope, so every screen gets it without each scope opting
    // in - a diagnostics readout that is missing from exactly the screen being diagnosed is worse
    // than useless. It is deliberately NOT a managed View: it belongs to no navigation stack, nothing
    // ever shows or hides it but the setting itself, and a Back press must never reach it.
    //
    // Three separate cadences, and each is a cost decision rather than a preference. Frame times are
    // sampled every tick, because a stutter that lands between two reads never happened as far as the
    // reader is concerned. The text is rebuilt ten times a second, because rebuilding a label's text
    // every frame makes UI Toolkit re-lay-out the panel every frame and the overlay starts showing its
    // own cost. The level walk runs once a second, because it is O(objects) and the editor routinely
    // holds tens of thousands of them - a number that changes only when the author edits something can
    // afford to lag by a second, and per-frame counters cannot.
    //
    // Nothing here runs while the overlay is hidden, which is the ordinary case - and the three
    // blocks under the frame line carry a switch of their own (UserSettings.Interface, all off by
    // default), so the level walk is not merely drawn less often but skipped outright while its
    // block is off.

    /// <summary>
    /// The diagnostics readout drawn over every screen: frame timings, how much of each per-frame
    /// buffer this frame actually used, how big the loaded level is, and process memory - the frame
    /// line always, the other three each behind their own setting. Purely
    /// informational and never interactive - the whole tree stays picking-mode Ignore, so a click
    /// lands on whatever is underneath it.
    /// </summary>
    public class StatsOverlayView : View, IInitializable, ITickable
    {
        private const float RefreshInterval = 0.1f;
        private const float LevelRefreshInterval = 1f;
        private const float BytesInMegabyte = 1024f * 1024f;

        private readonly GameData _gameData;
        private readonly LevelPlayer _levelPlayer;

        private readonly Label _frame;
        private readonly Label _objectsTitle;
        private readonly Label _objects;
        private readonly Label _levelTitle;
        private readonly Label _level;
        private readonly Label _memoryTitle;
        private readonly Label _memory;
        private readonly Label _profilingTitle;
        private readonly Label _profiling;

        private bool _showObjects;
        private bool _showLevel;
        private bool _showMemory;
        private bool _showProfiling;

        private readonly FrameTimeSampler _sampler = new();
        private readonly StringBuilder _builder = new(256);

        private float _sinceRefresh;
        private float _sinceLevelRefresh;
        private LevelStats _levelStats;

        public StatsOverlayView(GameData gameData, LevelPlayer levelPlayer, VisualElement root)
            : base(root, ManagedMode.View)
        {
            _gameData = gameData;
            _levelPlayer = levelPlayer;

            _frame = root.Q<Label>("stats-frame");
            _objectsTitle = root.Q<Label>("stats-objects-title");
            _objects = root.Q<Label>("stats-objects");
            _levelTitle = root.Q<Label>("stats-level-title");
            _level = root.Q<Label>("stats-level");
            _memoryTitle = root.Q<Label>("stats-memory-title");
            _memory = root.Q<Label>("stats-memory");
            _profilingTitle = root.Q<Label>("stats-profiling-title");
            _profiling = root.Q<Label>("stats-profiling");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _gameData.OnSettingsChanged += OnSettingsChanged;
            Apply(_gameData.Settings);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _gameData.OnSettingsChanged -= OnSettingsChanged;
        }

        protected override void ShowImpl()
        {
            base.ShowImpl();

            // Whatever the last frames before the overlay appeared cost, they were not measured under
            // the conditions the reader is about to judge - a screen swap alone is several of them.
            _sampler.Clear();
            _sinceRefresh = RefreshInterval;
            _sinceLevelRefresh = LevelRefreshInterval;
        }

        // A window that stays closed for most of a session, and nothing in it lives on the
        // scheduler - the two conditions Docs/Plans/UI_PANEL_COST_PLAN.md sets for this.
        protected override bool DetachWhenHidden => true;

        public void Tick()
        {
            if (!IsVisible) return;

            var delta = Time.unscaledDeltaTime;
            _sampler.Add(delta);

            // The walk is the one thing here whose cost is the LEVEL's rather than the overlay's,
            // so the switch skips collecting rather than skipping the label: a hidden block that
            // still counted twenty thousand objects once a second would be the expensive half kept.
            if (_showLevel)
            {
                _sinceLevelRefresh += delta;
                if (_sinceLevelRefresh >= LevelRefreshInterval)
                {
                    _sinceLevelRefresh = 0f;
                    _levelStats = LevelStatsUtils.Collect(_gameData.Level);
                }
            }

            _sinceRefresh += delta;
            if (_sinceRefresh < RefreshInterval) return;
            _sinceRefresh = 0f;

            RefreshFrame();
            if (_showObjects) RefreshObjects();
            if (_showLevel) RefreshLevel();
            if (_showMemory) RefreshMemory();
            if (_showProfiling) RefreshProfiling();
        }

        private void OnSettingsChanged(UserSettings settings) => Apply(settings);

        // Alignment is stored the way level content is authored (0,0 lower-left, Y up), so the flip
        // into UI Toolkit's own space is UIMath's. The element is then placed at that fraction of the
        // screen and pulled back by the same fraction of ITSELF, which is what makes 1,1 park the
        // overlay's own top-right corner in the screen's - a plain left/top would push it off screen.
        private void Apply(UserSettings settings)
        {
            var options = settings.Interface;
            SetVisible(options.StatsActive);

            _showObjects = options.StatsFrameObjects;
            _showLevel = options.StatsLevelObjects;
            _showMemory = options.StatsMemory;

            // `Profile.Available` is a const, so a release build folds this to false and the block
            // never appears however the setting is left - which is the honest answer there: nothing
            // in that build produces the numbers.
            _showProfiling = options.StatsProfiling && Profile.Available;

            // The recorders read nothing while the profiler is off, and off is the ordinary state in
            // a player - so switching the block on is what switches the profiler on. Done here rather
            // than per sample: it is a state change, not a per-frame question.
            if (_showProfiling) Profile.EnsureRunning();

            // `display`, not `visibility`: the plate has no size of its own and is laid out around
            // whatever is left, so a hidden block has to stop taking a row for the background to
            // shrink to what is actually drawn. Nothing here is ever picked either way.
            SetBlock(_objectsTitle, _objects, _showObjects);
            SetBlock(_levelTitle, _level, _showLevel);
            SetBlock(_memoryTitle, _memory, _showMemory);
            SetBlock(_profilingTitle, _profiling, _showProfiling);

            // A block switched back on would otherwise show the counts of whenever it was switched
            // off - a second of a stale frame time reads as a stutter that never happened.
            _sinceRefresh = RefreshInterval;
            _sinceLevelRefresh = LevelRefreshInterval;

            var anchor = UIMath.AlignmentToUIAnchor(
                new float2(options.StatsAlignmentX, options.StatsAlignmentY));

            Root.style.left = Length.Percent(anchor.x * 100f);
            Root.style.top = Length.Percent(anchor.y * 100f);
            Root.style.translate = new Translate(
                Length.Percent(anchor.x * -100f), Length.Percent(anchor.y * -100f));
        }

        private static void SetBlock(VisualElement title, VisualElement line, bool shown)
        {
            var display = shown ? DisplayStyle.Flex : DisplayStyle.None;
            title.style.display = display;
            line.style.display = display;
        }

        private void RefreshFrame()
        {
            var stats = _sampler.Resolve();
            if (stats.Count == 0)
            {
                _frame.text = "-";
                return;
            }

            _builder.Clear();
            _builder.Append(stats.Fps.ToString("0.0")).Append(" fps");
            _builder.Append("   ").Append(Milliseconds(stats.Average)).Append(" ms");
            _builder.Append("   min ").Append(Milliseconds(stats.Min));
            _builder.Append("   max ").Append(Milliseconds(stats.Max));
            _frame.text = _builder.ToString();
        }

        // "used / needed / allocated" per family. The middle number is what the frame ASKED for, so a
        // level that outgrew its buffers shows a required count above the capacity while the used one
        // sits pinned at it - that gap is the whole reason this block exists.
        private void RefreshObjects()
        {
            ref var frameState = ref _levelPlayer.LevelFrameState;
            if (!frameState.Initialized)
            {
                _objects.text = "-";
                return;
            }

            var ids = frameState.FrameIds;
            var capacities = frameState.Capacities;

            _builder.Clear();
            AppendFamily("Instances", ids.InstanceCount, ids.RequiredInstanceCount, capacities.Instances);
            _builder.Append('\n');
            AppendFamily("Shapes opaque", ids.ShapeOpaqueCount, ids.RequiredShapeOpaqueCount, capacities.ShapesOpaque);
            _builder.Append('\n');
            AppendFamily("Shapes transparent", ids.ShapeTransparentCount, ids.RequiredShapeTransparentCount,
                capacities.ShapesTransparent);
            _builder.Append('\n');
            AppendFamily("Effects", ids.EffectInstanceCount, ids.RequiredEffectInstanceCount, capacities.Effects);
            _builder.Append('\n');
            AppendFamily("Texts", ids.TextInstanceCount, ids.RequiredTextInstanceCount, capacities.Texts);
            _builder.Append('\n');
            AppendFamily("Audio tracks", ids.AudioTrackCount, ids.RequiredAudioTrackCount, capacities.Tracks);

            _objects.text = _builder.ToString();
        }

        private void RefreshLevel()
        {
            if (!_gameData.ValidLevel)
            {
                _level.text = "no level";
                return;
            }

            var objects = _levelStats.Objects;

            _builder.Clear();
            _builder.Append("Objects ").Append(objects.Total);
            _builder.Append(" (shape ").Append(objects.Shapes);
            _builder.Append(", text ").Append(objects.Texts);
            _builder.Append(",\neffect ").Append(objects.Effects);
            _builder.Append(", prefab ").Append(objects.Prefabs);
            _builder.Append(", plain ").Append(objects.Transforms).Append(')');
            _builder.Append("\nKeyframes ").Append(objects.Keyframes);
            _builder.Append("\nAudio tracks ").Append(_levelStats.AudioTracks);
            _builder.Append("\nResources ").Append(_levelStats.Resources.Total);
            _level.text = _builder.ToString();
        }

        // Profiler's totals are the process' own, not this level's, and they read zero in a player
        // built without the profiler - a zero here means "not measurable", never "nothing allocated".
        // THE ONE BLOCK THAT DOES NOT EXIST IN A RELEASE BUILD. `Profile.Available` is a const, so
        // everything guarded by it folds away there - the labels stay in the uxml (markup is not
        // compiled per symbol) but nothing ever fills or shows them.
        //
        // It reads the SAME markers the Profiler window does, through `Profile`, rather than timing
        // anything itself: a readout with its own private clock would be a second answer, free to
        // disagree with the window and with a `.raw` capture taken from the same session.
        private void RefreshProfiling()
        {
            if (!Profile.TrySampleReadout(out var readout)) return;

            _builder.Clear();
            _builder.Append("sim ").Append(readout.SimulateMs.ToString("F2")).Append(" ms");
            _builder.Append("\npanel ").Append(readout.PanelUpdateMs.ToString("F2")).Append(" ms");
            _builder.Append("\nelements ").Append(readout.Elements);
            _builder.Append(" (").Append(readout.HiddenElements).Append(" hidden)");
            _profiling.text = _builder.ToString();
        }

        private void RefreshMemory()
        {
            _builder.Clear();
            _builder.Append("GC heap ").Append(Megabytes(GC.GetTotalMemory(false))).Append(" MB");
            _builder.Append("\nUnity ").Append(Megabytes(Profiler.GetTotalAllocatedMemoryLong()));
            _builder.Append(" / ").Append(Megabytes(Profiler.GetTotalReservedMemoryLong())).Append(" MB");
            _memory.text = _builder.ToString();
        }

        private void AppendFamily(string name, int used, int required, int capacity)
        {
            _builder.Append(name).Append(' ').Append(used)
                .Append(" / ").Append(required)
                .Append(" / ").Append(capacity);
        }

        private static string Milliseconds(float seconds) => (seconds * 1000f).ToString("0.00");
        private static string Megabytes(long bytes) => (bytes / BytesInMegabyte).ToString("0.0");
    }
}