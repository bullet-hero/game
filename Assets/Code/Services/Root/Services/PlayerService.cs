using System;
using System.Threading;
using BH.Core;
using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.Core.Models.Primitives;
using BH.Core.Services;
using BH.GamePlayer;
using BH.GamePlayer.Models;
using BH.SDK.Rules;
using BH.SDK.Utils;
using BH.Services.Root.Models;
using BH.Services.Root.Utils;
using BH.Services.Shared;
using BH.Shared.Logging;
using BH.Shared.Progress;
using BH.Shared.Utils;
using Cysharp.Threading.Tasks;
using UniRx;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.Root.Services
{
    public class PlayerService : ITickable
    {
        private readonly GameData _gameData;
        private readonly PlayData _data;
        private readonly LevelPlayer _player;

        private readonly RegistryManager _registryManager;
        private readonly LevelStateBuilder _levelStateBuilder;
        private readonly ResourceSettings _resourceSettings;
        private readonly ILoadingProgress _loading;
        private readonly IDisposable _capacityLimitSubscription;
        private readonly IDisposable _lowMemorySubscription;

        /// <summary> True while <see cref="InitLevel"/> is assembling the level across frames. </summary>
        private bool _building;

        public bool IsInitialized { get; private set; }
        public bool IsStarted { get; private set; }
        public bool AllowInput => IsInitialized && IsStarted && _data.playInframe;

        private readonly Subject<Unit> _levelInitialized = new();
        private readonly Subject<Unit> _levelDisposed = new();
        private readonly Subject<Unit> _levelStarted = new();
        private readonly Subject<Unit> _levelStopped = new();
        private readonly Subject<bool> _levelSimulated = new();
        private readonly Subject<PlayData> _levelTimeSimulated = new();
        private readonly Subject<Unit> _forceUpdated = new();

        public IObservable<Unit> LevelInitialized => _levelInitialized;
        public IObservable<Unit> LevelDisposed => _levelDisposed;
        public IObservable<Unit> LevelStarted => _levelStarted;
        public IObservable<Unit> LevelStopped => _levelStopped;
        public IObservable<bool> LevelSimulated => _levelSimulated;
        public IObservable<PlayData> LevelTimeSimulated => _levelTimeSimulated;

        // The playhead's CONTENT changed while its number stood still - an edit, an undo, a step
        // of a history jump, a reseed. Nothing about the frame index can notice that, so anything
        // caching what a frame contains has to be told. Every editor path that mutates a level
        // already routes through ForceUpdate, which is why one observable here covers all of them
        // without Services.Root learning that GameEditor exists.

        /// <summary> The current frame has to be re-read: its content changed underneath it. </summary>
        public IObservable<Unit> ForceUpdated => _forceUpdated;

        public PlayerService(GameData gameData, PlayData data, LevelPlayer player, RegistryManager registryManager,
            LevelStateBuilder levelStateBuilder, ResourceSettings resourceSettings, UserLogger userLogger,
            ILoadingProgress loading, LowMemoryService lowMemory)
        {
            // THE SECOND TRIGGER, AND IT CANNOT BE THE FIRST. A warning arrives whenever the OS says
            // so, which is usually mid-level - and a trim compacts and renumbers native collections
            // the jobs are reading, so the only safe moment is the one DisposeLevel already is. What
            // this catches is the session sitting in a menu with the heaviest level of the evening
            // still reserved underneath it, which the close-time path deliberately skipped because
            // the next level looked likely to want it.
            _lowMemorySubscription = lowMemory.Triggered.Subscribe(_ =>
            {
                if (_data.levelInitialized) return;
                _levelStateBuilder.ShrinkLevelState(ref _gameData.LevelState);
            });

            _gameData = gameData;
            _data = data;
            _player = player;

            _registryManager = registryManager;
            _levelStateBuilder = levelStateBuilder;
            _resourceSettings = resourceSettings;
            _loading = loading;

            // The player itself can't reach UserLogger (it lives one layer above GamePlayer), so the
            // player-facing half of the "this level is too heavy for this device" report is wired here.
            _capacityLimitSubscription = _player.CapacityLimitReached.Subscribe(required =>
                userLogger.ErrorKey("root_player_capacity-limit", required));
        }

        public void InitGame()
        {
            _registryManager.RegisterGameDefined();
            _levelStateBuilder.Create(ref _gameData.LevelState);

            _data.initialized = true;
        }

        public void DisposeGame()
        {
            _data.initialized = false;

            _capacityLimitSubscription.Dispose();
            _lowMemorySubscription.Dispose();

            _levelInitialized.Dispose();
            _levelDisposed.Dispose();
            _levelStarted.Dispose();
            _levelStopped.Dispose();
            _levelTimeSimulated.Dispose();
            _levelSimulated.Dispose();
            _forceUpdated.Dispose();

            _gameData.LevelState.Dispose();
            _registryManager.UnregisterGameDefined();
        }

        // THE TWO STAGES ARE REPORTED HERE, not by the callers, and the line that moved is the one
        // that was wrong: both of them reported `Building` AFTER this method returned, so the whole
        // main-thread LevelState build ran under a screen still saying `Resources`. That is the exact
        // confusion `ILoadingProgress`' own header warns about - `Building` is the stage the spinner
        // stops moving in, so it has to be up WHILE it does.
        //
        // It also makes the two halves separately measurable, which is what a heavy level needed:
        // waiting on a level's own audio and images is a different problem from the build, and one
        // stage covering both said nothing about which.

        public async UniTask InitLevel(CancellationToken token = new())
        {
            if (_data.levelInitialized)
                DisposeLevel();

            _gameData.AssertAll();

            // CANCELLING HERE MUST LEAVE `LevelState` UNTOUCHED, which is what makes the abandon path
            // above this a one-liner: nothing has been added yet, so nothing has to be taken out, and
            // `IsInitialized` stays false so no caller mistakes a half-load for a load. What DOES
            // have to be undone is the images and audio that arrived before the press - the registry
            // is app-wide and would otherwise carry a cancelled level's resources into the next one.
            _loading.Report(LoadingStage.Resources);
            try
            {
                await _registryManager.LoadUserDefined(_gameData.Level.Resources,
                    _gameData.ResourceContext, token);
            }
            catch (OperationCanceledException)
            {
                _registryManager.UnloadUserDefined(_gameData.Level.Resources);
                throw;
            }

            _loading.Report(LoadingStage.Building);

            // THE ONE PLACE THAT KNOWS BOTH NUMBERS - what is reserved and what the level about to be
            // built wants. Between two heavy levels it declines and nothing is copied; between a heavy
            // one and a light one it trims ONCE, here, instead of trimming at the close and growing
            // back through this very build. It runs before the build for that reason: a trim compacts
            // and renumbers, which is only safe while nothing has been added.
            _levelStateBuilder.ShrinkLevelState(ref _gameData.LevelState, _gameData.Level.Game.Objects.Count);

            // Highest tier of seed resolution - the launch screen's own field, if the player filled
            // one in. PlayerInfo may be uninitialized here (a level opened straight into the editor
            // never went through a launch screen), which reads as 0 and defers to the level.
            var seedOverride = _gameData.PlayerInfo.Initialized ? _gameData.PlayerInfo.Seed : LevelRules.NullSeed;
            await BuildLevelAsync(seedOverride, token);
            _player.TextCharacterCache.UpdateCache(_gameData.Level.Hints);

            EnsureLevelCapacity();

            Apply(_gameData.PlayerInfo);

            // THE FLAG IS RAISED BEFORE THE EVENT THAT ANNOUNCES IT, and it used to be raised two
            // lines after. Every surface guarding on `PlayData.levelInitialized` -
            // FrameHierarchyView.UpdateFrame among them - therefore returned early from inside the
            // very notification meant to rebuild it. The failure only showed when a level was opened
            // from INSIDE the editor: entering the editor builds its screens after the load, so they
            // read the model directly and never needed the event, while switching levels left the
            // object list drawing the previous one. LevelTimelineView survived by accident, guarding
            // on LevelState.Initialized instead, which the build sets.
            //
            // Restart still comes AFTER, keeping LevelInitialized ahead of the LevelStarted its
            // Stop/Resume pair raises - a subscriber that rebuilds itself per run has always been
            // able to assume the level it is rebuilding for was announced first.
            _data.levelInitialized = true;
            ObserveInitialize();
            Restart();

            ResetLoopRange();
        }

        // ONE OBJECT AT A TIME, AND THE `ref` IS WHY THE LOOP IS HERE. `LevelStateBuilder.StepAddLevel`
        // takes `ref LevelState`, and a `ref` local cannot live across an `await` - so the driver has
        // to sit where the state itself does, calling back in once per frame. That is the same shape
        // `OperationHistoryJumpService` records for a history walk, and the bake's for the same
        // reason one layer up.
        //
        // A CANCELLED BUILD IS FINISHED BEFORE IT IS UNDONE. Half a level in `LevelState` is not a
        // state anything here can tear down safely - `RemoveLevel` walks what was ADDED, and what was
        // added would be missing its interval tree, its audio and its composite shapes. Running the
        // rest with no budget costs at most what was left of a stage measured at 0.6 s on the
        // heaviest level in the corpus, and buys an unwind that is the ordinary one rather than a
        // second, half-tested path.

        /// <summary> Builds the level into <see cref="GameData.LevelState"/> across frames. </summary>
        private async UniTask BuildLevelAsync(int seedOverride, CancellationToken token)
        {
            var job = _levelStateBuilder.BeginAddLevel(_gameData.Level, ref _gameData.LevelState, seedOverride);

            _building = true;
            try
            {
                while (_levelStateBuilder.StepAddLevel(job, ref _gameData.LevelState, BuildBudgetMs))
                {
                    _loading.ReportProgress(job.Progress);

                    token.ThrowIfCancellationRequested();
                    await UniTask.Yield(PlayerLoopTiming.Update);
                }
            }
            catch (OperationCanceledException)
            {
                while (_levelStateBuilder.StepAddLevel(job, ref _gameData.LevelState, LevelStateBuilder.NoBudget))
                {
                }

                _levelStateBuilder.RemoveLevel(_gameData.Level, ref _gameData.LevelState);
                _registryManager.UnloadUserDefined(_gameData.Level.Resources);
                throw;
            }
            finally
            {
                _building = false;
            }
        }

        // The bake's own slice, and for the same reason: long enough that the per-frame overhead is
        // noise against it, short enough that the frame it runs in still draws.
        private const double BuildBudgetMs = 8d;

        public void DisposeLevel()
        {
            _data.levelInitialized = false;
            Exit();
            ObserveStop();
            ObserveDispose();

            _player.ClearLevel();
            _player.ResetCapacity();
            _levelStateBuilder.RemoveLevel(_gameData.Level, ref _gameData.LevelState);
            if (_gameData.Level != null)
                _registryManager.UnloadUserDefined(_gameData.Level.Resources);

            // RemoveLevel drops each text object's entry as it goes; this catches anything an
            // inframe object left behind, so a text id can never carry into the next level.
            _gameData.LevelState.Texts.Clear();

            // NOT TRIMMED HERE, and that is the point of the split. A level change is close-then-open,
            // so a trim at the close is undone by the open: the same collections grow straight back,
            // by doubling, one reallocation per doubling. The decision moved to InitLevel, which is
            // the only place that knows what is about to be built - see the call there and Core's
            // LevelStateShrinkPolicy. A close with nothing following holds its buffers until the next
            // load or a low-memory warning, which is what that subscription in the constructor is for.
        }

        public void Tick()
        {
            // NOTHING IS SIMULATED BEFORE InitGame, and this guard is what says so. LevelState's
            // native collections are allocated there, while ticking starts the moment the container
            // is built - and RootEntryPoint reaches InitGame only after two awaits (the settings
            // file and the statistics file, both real requests). So there is a window of at least
            // one frame where this ran against an unallocated state, and BOTH branches below call
            // Simulate: the else branch is not a safe path, it is the same jobs over an empty level.
            //
            // It surfaced as "Frame2Id.Intervals has not been assigned or constructed" out of
            // BuildIdsJob - a scheduling error rather than a null, since the collection is a struct.
            // The same window reopens after a domain reload in Play mode, which is why this is a
            // lifecycle check rather than a one-off ordering fix.
            if (!_data.initialized) return;

            // NOTHING IS SIMULATED WHILE THE LEVEL IS BEING BUILT, and that guard is what made the
            // build steppable at all. `Building` yields the frame back between batches so it can be
            // cancelled and report a number, and both branches below call `Simulate` - over a
            // `LevelState` holding half a level whose per-frame buffers have not been grown yet
            // (EnsureLevelCapacity runs after the build). Not advancing the clock here is correct
            // rather than incidental: the level is not being played, it is being assembled.
            if (_building) return;

            ProcessTime();

            if (_data.levelInitialized)
            {
                ApplyLoop();
                _levelTimeSimulated.OnNext(_data);
                var frameChanged = ProcessFrame();

                _player.Simulate(ref _gameData.LevelState,
                    PlayerUtils.CreateData(_data, _gameData.PlayerTime, ref _gameData.LevelState));
                _levelSimulated.OnNext(frameChanged);
            }
            else
            {
                _player.Simulate(ref _gameData.LevelState, PlayerUtils.CreateData(_data, _gameData.PlayerTime));
            }
        }

        // Clamped here rather than trusted: PlayerInfo.Speed comes from a launch screen's slider,
        // and speedModifier feeds both the level clock and every AudioSource's pitch.
        public void Apply(LevelPlayerInfo playerInfo)
        {
            _data.speedModifier = FrameUtils.ClampSpeed(playerInfo.Speed);
        }

        /// <summary>
        /// Preallocates the per-frame buffers for the level being loaded, so playback doesn't have to
        /// grow them (and stutter) on its heaviest frame. The level's own stored hint is only ever a
        /// lower bound - it may be stale, or written by a tool that measured something else - so the
        /// real peak is always measured here as well.
        /// </summary>
        private void EnsureLevelCapacity()
        {
            // Measured with the SAME verdicts the renderer will use - LevelState was populated by
            // AddLevel just above, so every shape already carries its resolved opaque/transparent
            // decision. Without the resolver every Auto object (the default) counts as transparent,
            // which leaves the opaque pool at its recommended size and drops the overflow on the
            // heaviest frame - the exact stutter this preallocation exists to prevent.
            var shaders = _gameData.LevelState.ShapeInstances.Shaders;
            var measured = FrameCapacities.FromHint(LevelCapacityUtils.GetPeakUsage(_gameData.Level,
                shape => shaders.TryGetValue(shape.ObjectId, out var opaque) && opaque));
            var hinted = FrameCapacities.FromHint(_gameData.Level.Hints?.Limits);

            // Room on top of the level itself: the reserved camera slot, plus the "inframe" objects
            // the editor and the player avatar create live - those are never part of the level file
            // and are added on top of whatever it holds.
            var inframe = _resourceSettings.InframeCapacity;
            // The whole shape reserve goes to the TRANSPARENT pool, not split between the two:
            // every inframe object is an editor overlay - gizmo handles, selection borders,
            // marching ants - and every one of them is drawn on alpha and above content, so they
            // take AddInframe's transparent default. Reserving opaque slots for them would
            // allocate a pool nothing here can enter. (The menu background is inframe too and does
            // ask for opaque, but it lives outside any level and never reaches this reserve.)
            //
            // Effects and texts take their own, far smaller numbers rather than this one - a slot
            // there is a GameObject instantiated at load, not a buffer entry. See ResourceSettings.
            var reserve = new FrameCapacities(FrameIndex.Reserved + inframe, 0, inframe,
                _resourceSettings.InframeEffectsCapacity, _resourceSettings.InframeTextsCapacity, 0);

            _player.EnsureCapacity(FrameCapacities.Max(measured, hinted) + reserve);
        }

        // A stale loop range from a previous GameEditor session must never leak into a fresh
        // level load or into the Editor -> Game round trip (Menu/Game never set these fields
        // themselves) - see PlayData.loopRangeActive.
        private void ResetLoopRange()
        {
            _data.loopRangeActive = false;
            _data.loopWraps = true;
            _data.loopStartFrame = FrameRules.NoFrame;
            _data.loopEndFrame = FrameRules.NoFrame;
        }

        // Editor -> Game round trip fast path (see GameData.IsEditorRoundTrip): the level is
        // already loaded/added into LevelState (EditorService skipped DisposeLevel on the way
        // out) - just apply the chosen player options and (re)start playback instead of a
        // redundant disk reload + registry reload that InitLevel would otherwise do.
        public void ResumeExistingLevel(LevelPlayerInfo playerInfo)
        {
            // The one thing this fast path cannot skip: LevelState already carries whatever seed the
            // editor session resolved, which is not what this launch asked for. Re-resolving here
            // covers all three cases at once - the launch field wins if set, the level's own seed
            // otherwise, and a fresh one when neither is, exactly as a full InitLevel would.
            _gameData.LevelState.Settings.Seed =
                SettingsGroup.ResolveSeed(playerInfo.Seed, _gameData.Level.Settings.Seed);

            Apply(playerInfo);
            ResetLoopRange();
            Restart();
        }

        // THE RETURN LEG, and the two of them are a pair: ResumeExistingLevel hands a level the
        // editor still holds to a RUN, this hands it back to an EDITOR SESSION. It exists because
        // PlayData and the lifecycle flags below are root state that survives the scope swap, while
        // everything that would re-establish them lives in InitLevel - which the round trip skips on
        // purpose. Without it the editor came back with playInframe cleared by the game screen's own
        // Stop(), which is a state nothing in that session sets again: MarchingLinesPool stops
        // expanding its dashes, so the camera rect, the selection outline and the gizmo handles all
        // go quiet at once, and the inframe clock reports a zero delta forever.
        //
        // THE INVARIANT THIS KEEPS is that playInframe is true in every scope that is not mid-
        // teardown. Pause is the one thing allowed to clear it, and only for as long as a run is
        // paused; an exit must put it back, which Exit() does and Stop() does not.

        /// <summary> Hands a level already in LevelState back to an EDITOR session, paused, with the
        /// playhead and speed the author left - see <see cref="ResumeExistingLevel"/>. </summary>
        public void ResumeEditingExistingLevel(EditorPlaybackHandoff handoff)
        {
            handoff.Resolve(out var timeLevel, out var speedModifier);
            _data.timeLevel = timeLevel;
            _data.speedModifier = speedModifier;
            ResetLoopRange();

            // Not Restart (that replays from frame one, which is not what returning from a test run
            // means) and not Resume (the editor comes back paused). The seed is left alone too - it
            // is playback state the editor's own reseed button owns, and the level is unchanged.
            _data.playLevel = false;
            _data.playInframe = true;

            // What raises IsStarted and fires LevelStarted - the event EditorAvatarService needs to
            // create the preview player at all, and which fired last in the scope that is now gone.
            // Guarded by IsStarted, so a session that somehow already started sees a no-op.
            ObserveStart();
            ForceUpdate();
        }

        // Deliberately ignores both authored tiers: this is "roll another one", and honouring
        // Level.Settings.Seed here would make the button do nothing on exactly the levels whose
        // randomness an author most wants to preview. It changes no model data and is not undoable -
        // the runtime seed is playback state, not level content, so the level stays as authored and
        // reloading it resolves the seed from scratch again.

        /// <summary> Rolls a fresh runtime seed for the loaded level and re-renders the frame. </summary>
        public uint RegenerateSeed()
        {
            var seed = SettingsGroup.GenerateSeed();
            LevelRules.AssertSeed(seed);

            _gameData.LevelState.Settings.Seed = unchecked((uint)seed);
            ForceUpdate();
            return _gameData.LevelState.Settings.Seed;
        }

        /// <summary> Seed playback is currently running on - never zero once a level is loaded. </summary>
        public uint CurrentSeed => _gameData.LevelState.Initialized ? _gameData.LevelState.Settings.Seed : 0u;

        /// <summary> Re-resolves the seed with <paramref name="seed"/> as the highest-priority override,
        /// exactly as <see cref="ResumeExistingLevel"/> does for a launch - the level's own seed when
        /// this is <see cref="LevelRules.NullSeed"/>, a fresh one when neither is set. </summary>
        public uint ApplySeed(int seed)
        {
            if (!_gameData.LevelState.Initialized || _gameData.Level == null) return 0u;

            _gameData.LevelState.Settings.Seed = SettingsGroup.ResolveSeed(seed, _gameData.Level.Settings.Seed);
            ForceUpdate();
            return _gameData.LevelState.Settings.Seed;
        }

        /// <summary> Puts back a seed read earlier from <see cref="CurrentSeed"/>, untouched by any
        /// resolution - what the video export restores when it ends. </summary>
        public void RestoreSeed(uint seed)
        {
            if (!_gameData.LevelState.Initialized || seed == 0u) return;

            _gameData.LevelState.Settings.Seed = seed;
            ForceUpdate();
        }

        // See LevelPlayer.ClearFrame - forwarded here so callers only need PlayerService.
        public void ClearFrame() => _player.ClearFrame();

        public void Restart()
        {
            Stop();
            _data.timeLevel = 0f;
            Resume();
        }

        // THE TWO WAYS BACK TO A CHECKPOINT, and which one a caller wants is decided by whether the
        // run ended. RestartFrom is Restart with a frame other than zero - it goes through
        // Stop/Resume, so LevelStopped/LevelStarted fire and everything that rebuilds itself per run
        // (the avatar, the life count, the result screen) does. SeekFrame moves the playhead of a run
        // that is still going: nothing is torn down, and a screen watching LevelStopped is never told
        // a run ended that did not.

        /// <summary> Restarts playback from <paramref name="frame"/> instead of the level's start. </summary>
        public void RestartFrom(int frame)
        {
            Stop();
            _data.SetFrame(frame, Framerate);
            Resume();
        }

        /// <summary> Moves the playhead of a RUNNING level, leaving the run itself alone. </summary>
        public void SeekFrame(int frame)
        {
            _data.SetFrame(frame, Framerate);
            ForceUpdate();
        }

        public void Resume()
        {
            ObserveStart();
            _data.playLevel = true;
            _data.playInframe = true;
        }

        public void Pause()
        {
            _data.playLevel = false;
            _data.playInframe = false;
        }

        public void Exit()
        {
            _data.playLevel = false;
            _data.playInframe = true;
        }

        public void Stop()
        {
            Pause();
            ObserveStop();
        }

        private void ObserveInitialize()
        {
            if (IsInitialized) return;
            BHLogger.Log<PlayerService>("LevelInitialized");
            IsInitialized = true;
            if (!_levelInitialized.HasObservers) return;
            _levelInitialized.OnNext(Unit.Default);
        }

        private void ObserveDispose()
        {
            if (!IsInitialized) return;
            BHLogger.Log<PlayerService>("LevelDisposed");
            IsInitialized = false;
            if (!_levelDisposed.HasObservers) return;
            _levelDisposed.OnNext(Unit.Default);
        }

        private void ObserveStart()
        {
            if (IsStarted) return;
            BHLogger.Log<PlayerService>("LevelStarted");
            IsStarted = true;
            if (!_levelStarted.HasObservers) return;
            _levelStarted.OnNext(Unit.Default);
        }

        private void ObserveStop()
        {
            if (!IsStarted) return;
            BHLogger.Log<PlayerService>("LevelStopped");
            IsStarted = false;
            if (!_levelStopped.HasObservers) return;
            _levelStopped.OnNext(Unit.Default);
        }

        public int FrameDuration => _gameData.Level.Settings.FrameDuration;
        public int Framerate => _gameData.Level.Settings.Fps;

        // FrameDuration is a COUNT, so the length goes through the COUNT conversion: a level of N
        // frames lasts exactly N/framerate seconds, which is also the time of its end boundary. It
        // must NOT go through ToTime, which takes a frame POSITION and subtracts the origin - that
        // would report the level one frame short. This used to be an integer division of
        // FrameDuration by Framerate, which truncated every level whose length wasn't a whole
        // number of seconds down to the previous one (90 frames at 60fps reported 1s, not 1.5s)
        // and made GameService cut playback short by up to a second.

        /// <summary> Level length in seconds, i.e. the time of its end boundary. </summary>
        public float SecondsDuration => FrameUtils.ToSecondsCount(FrameDuration, Framerate);

        // Progress measures from the first frame rather than from the frame number itself - on frame
        // one nothing has played yet, which is the same thing the old zero-based frame number said by
        // accident - and it divides by the span between the first frame and the LAST, so the end of
        // the level reads as 1 rather than as (N-1)/N. Both halves of that live in FrameRules; this
        // used to spell the division out and was the reason a completed level reported 99.9%.
        public float GetLevelProgress(int frame) => FrameRules.ProgressOf(frame, FrameDuration);
        public float GetLevelProgress() => GetLevelProgress(_data.frameLevel);
        public float GetLevelPercent(int frame) => GetLevelProgress(frame) * 100f;
        public float GetLevelPercent() => GetLevelProgress() * 100f;

        // Populated externally (see PlayData.loopRangeActive) - GameEditor's EditorPanelsService is
        // the only current writer, computing either the whole level [0, FrameDuration] or, while the
        // Local timeline tab is focused on a single selected object, that object's own
        // [StartFrame, EndFrame]. Without this, playback just ran timeLevel past FrameDuration
        // forever with nothing pausing or wrapping it back.
        private void ApplyLoop()
        {
            if (!_data.loopRangeActive || !_data.playLevel) return;
            if (_data.loopEndFrame <= _data.loopStartFrame) return;

            var endTime = FrameUtils.ToTime(_data.loopEndFrame, Framerate);
            if (_data.timeLevel < endTime) return;

            if (_data.loopWraps)
            {
                var startTime = FrameUtils.ToTime(_data.loopStartFrame, Framerate);
                var range = endTime - startTime;
                _data.timeLevel = startTime + (_data.timeLevel - startTime) % range;
            }
            else
            {
                // Parked on the last FRAME, not on the end boundary: loopEndFrame is exclusive, so
                // its own time converts back to a frame that is one past the end of the timeline -
                // a level of 90 frames would sit on frame 90, which no timeline, ruler or interval
                // tree has a cell for.
                _data.timeLevel = FrameUtils.ToTime(_data.loopEndFrame - 1, Framerate);
                Pause();
            }
        }

        // A STOPPED CLOCK REPORTS A ZERO DELTA, AND THE else BRANCH IS THE WHOLE OF THAT. PlayerTime
        // is the inframe clock's SNAPSHOT, and while playInframe was false it simply was not
        // rewritten - so it went on carrying the delta of a frame that was no longer happening,
        // frozen Time and all. That pair is not a paused clock, it is a contradiction: every window
        // test downstream reads a Time that never advances, so a window that was open when the pause
        // landed stays open forever, while every `speed * DeltaTime` step reads a live delta and
        // keeps moving.
        //
        // The avatar is where it showed. AvatarMovement.Step has two branches that supply a direction
        // of their OWN rather than taking one from the input - the knockback and the dash - so
        // AvatarInput.None, which is all a gated BaseAvatarService hands out, did not stop either of
        // them. A hit therefore shoved the avatar at KnockoutSpeed for as long as the pause menu was
        // open, over a level whose effects and both counters had visibly stopped. A dash did the same
        // only when it was launched from a standstill: DashHadMove scales a steered dash by the input
        // still being held, so an empty input already took that one to zero. Nothing about any of it
        // is device-specific - it is only easiest to meet on a pad, where Cancel sits beside the dash
        // button.
        //
        // Writing it every frame rather than only on the transition, because this is a snapshot of a
        // clock rather than an event: whoever reads it next frame must see the state it is in now.

        private void ProcessTime()
        {
            var deltaTime = Time.deltaTime;
            if (_data.playLevel)
            {
                _data.timeLevel += deltaTime * _data.speedModifier;
            }

            if (_data.playInframe)
            {
                _data.timeInframe += deltaTime;
                _gameData.PlayerTime = new TimeData(_data.timeInframe, deltaTime);
            }
            else
            {
                _gameData.PlayerTime = new TimeData(_data.timeInframe, 0f);
            }
        }

        // The last cell of a level of N frames is N; N + 1 is the end BOUNDARY, and simulating
        // it means every consumer downstream (the interval tree query, the timeline cursor, the frame
        // label) is handed a frame the timeline has no cell for. Time can legitimately run past that
        // boundary - nothing pauses playback unless a loop range is set, and PlayData.timeLevel is
        // free-running - so the clamp belongs here, at the one place time becomes a frame number,
        // rather than at each of those consumers.

        private bool _forceFrameChanged;

        private bool ProcessFrame()
        {
            var frame = FrameRules.MinFrame;
            if (FrameRules.IsValidTime(_data.timeLevel))
                frame = FrameUtils.ToFrame(_data.timeLevel, Framerate);

            var lastFrame = FrameRules.LastFrameOf(FrameDuration);
            if (lastFrame < FrameRules.MinFrame) lastFrame = FrameRules.MinFrame;
            if (frame > lastFrame) frame = lastFrame;

            var lastFrameLevel = _data.frameLevel;
            _data.frameLevel = frame;

            if (_forceFrameChanged)
            {
                _forceFrameChanged = false;
                return true;
            }

            return lastFrameLevel != _data.frameLevel;
        }

        public void ForceUpdate()
        {
            _forceFrameChanged = true;
            _player.ForceRefreshEffects();
            _forceUpdated.OnNext(Unit.Default);
        }
    }
}