using System;
using System.Text;
using BH.Core.Utils;
using BH.GamePlayer;
using BH.SDK.Models;
using BH.SDK.Utils;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Shared.Profiling;
using BH.Shared.Utils;
using SimpleUITK;
using UniRx;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.Root.ViewsUnmanaged
{
    // EVERY STRING HERE IS DELIBERATELY ENGLISH: a diagnostics readout pasted into bug reports, where a
    // translation would make two reports of one problem unmatchable.

    // Not a managed View (no stack, only the setting shows it, Back never reaches it). Cadences are cost
    // decisions: frame times every tick, text at 10 Hz (a per-frame label rewrite re-lays-out the panel), the
    // O(objects) level walk once a second and skipped outright while its block is off.

    /// <summary>
    /// The diagnostics readout drawn over every screen: frame timings, buffer use, level size and process
    /// memory (frame line always, the rest each behind a setting). Never interactive: picking-mode Ignore.
    /// </summary>
    public class StatsOverlayView : View, IInitializable, ITickable
    {
        private const float RefreshInterval = 0.1f;
        private const float LevelRefreshInterval = 1f;
        private const float BytesInMegabyte = 1024f * 1024f;

        private readonly GameData _gameData;
        private readonly LevelPlayer _levelPlayer;
        private readonly DeviceBenchmarkService _benchmark;
        private IDisposable _benchmarkRunning;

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

        // The stress test shows every block in the top-left corner, whatever the settings say; the benchmark
        // overlay takes the other side.
        private bool _benchmarkForced;

        private readonly FrameTimeSampler _sampler = new();
        private readonly StringBuilder _builder = new(256);

        private float _sinceRefresh;
        private float _sinceLevelRefresh;
        private LevelStats _levelStats;

        public StatsOverlayView(GameData gameData, LevelPlayer levelPlayer, DeviceBenchmarkService benchmark,
            VisualElement root)
            : base(root, ManagedMode.View)
        {
            _gameData = gameData;
            _levelPlayer = levelPlayer;
            _benchmark = benchmark;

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
            _benchmarkRunning = _benchmark.RunningChanged.Subscribe(running =>
            {
                _benchmarkForced = running;
                Apply(_gameData.Settings);
            });
            Apply(_gameData.Settings);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _gameData.OnSettingsChanged -= OnSettingsChanged;
            _benchmarkRunning?.Dispose();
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
        // scheduler - the two conditions Docs/Plans/UI_PANEL_COST_PLAN_COMPLETED.md sets for this.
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

        // Alignment is stored as level content is (0,0 lower-left, Y up) and flipped by UIMath. The element
        // sits at that fraction of the screen and is pulled back by the same fraction of ITSELF, so 1,1 parks
        // its own top-right corner in the screen's.
        private void Apply(UserSettings settings)
        {
            var options = settings.Interface;
            var forced = _benchmarkForced;
            SetVisible(forced || options.StatsActive);

            _showObjects = forced || options.StatsFrameObjects;
            _showLevel = forced || options.StatsLevelObjects;
            _showMemory = forced || options.StatsMemory;

            // `Profile.Available` is a const, so a release build folds this to false and the block
            // never appears however the setting is left - which is the honest answer there: nothing
            // in that build produces the numbers.
            _showProfiling = (forced || options.StatsProfiling) && Profile.Available;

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

            var anchor = UIMath.AlignmentToUIAnchor(forced
                ? new float2(0f, 1f)
                : new float2(options.StatsAlignmentX, options.StatsAlignmentY));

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

        // Profiler totals are the process', not the level's, and read zero in a player without the profiler
        // (zero means not measurable). The one block absent from a release build: Profile.Available is const.
        // Reads the SAME markers as the Profiler window, never a clock of its own.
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