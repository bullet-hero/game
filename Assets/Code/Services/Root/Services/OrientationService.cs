using System;
using System.Collections.Generic;
using BH.Core.Models;
using BH.Core.Utils;
using BH.SDK.Models.Enums.Settings;
using BH.Services.Shared;
using BH.Services.Shared.Controls;
using BH.Shared.Logging;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.Root.Services
{
    // ACTUATION AND MEASUREMENT ARE TWO DIFFERENT JOBS, and this service does both without letting
    // them meet. On a phone it TELLS the device which axis to hold; everywhere it MEASURES the frame
    // it was given and marks the panel `portrait` or `landscape` so every screen can lay itself out
    // for it. Neither follows from the other: a phone locked to Horizontal never measures portrait,
    // and a PC window dragged narrow measures portrait with nothing actuated at all. That is what
    // makes one system serve a phone and a resized desktop window at once - a monitor behaves like a
    // phone whose orientation is changed from the outside, and the game only reports it.
    //
    // IT IS THE SIBLING OF SafeAreaService and takes its roots the same way, through
    // Register/Unregister rather than by holding ScreenPanel - which is also what keeps it
    // constructible in an EditMode test with no panel in existence.
    //
    // WHERE IT DELIBERATELY DIFFERS FROM THAT SERVICE IS THE GATE ON EVERY WRITE. SafeAreaService
    // re-applies every frame because writing a margin is free and catching a layout event at the
    // right moment is not. Writing Screen.orientation or an autorotate flag is NOT free: on Android
    // each write can force a configuration change, a surface recreation and - through
    // OverlayUIPanelService's own size check - a rebuild of the UI render texture. So the resolved
    // lock is computed every frame and written only when it moved. The class flip is gated for a
    // different reason: it is a full restyle plus a relayout of the panel.
    //
    // BOOT IS THE FIRST TICK, not an IInitializable and not a hook in SettingsApplier, and that is a
    // deliberate difference from AntiAliasingApplier. Anti-aliasing has to be event-driven because
    // URP rebuilds its render targets on every sample-count write, so something has to own the
    // moment. An orientation is cheap to COMPUTE and is compared before it is WRITTEN - and polling
    // is the only thing that catches the two inputs which raise no settings event at all: which
    // screen is live, and which level is loaded.

    /// <summary>
    /// Resolves and applies the screen's orientation - the axis lock a phone is told to take, and
    /// the portrait/landscape class every screen lays itself out against.
    /// </summary>
    public class OrientationService : ITickable, IDisposable
    {
        /// <summary> On the panel root while the frame is taller than it is wide. </summary>
        public const string PortraitClass = "portrait";

        /// <summary> On the panel root while the frame is wider than it is tall. </summary>
        public const string LandscapeClass = "landscape";

        // One line per change, carrying every input the answer was computed from. "Nothing rotated"
        // has four causes that look identical on screen - a plain Game view rather than the Device
        // Simulator, a desktop platform kind, a level overriding the setting, or a context still on
        // Shell - and the line says which one it is.
        private const bool LogChanges = true;

        private readonly GameData _data;
        private readonly ControlService _controls;

        private readonly List<VisualElement> _roots = new();
        private readonly Subject<bool> _portraitChanged = new();

        private OrientationContext _context = OrientationContext.Shell;

        private bool _portrait;
        private bool _portraitKnown;

        private ScreenOrientationLock _appliedLock;
        private bool _lockApplied;

        private Vector2Int _screenSize;
        private ScreenOrientation _screenOrientation;
        private bool _orientationKnown;

        private bool _captured;
        private ScreenOrientation _orientationBefore;
        private bool _portraitBefore;
        private bool _portraitUpsideDownBefore;
        private bool _landscapeLeftBefore;
        private bool _landscapeRightBefore;

        public OrientationService(GameData data, ControlService controls)
        {
            _data = data;
            _controls = controls;
        }

        /// <summary> Whether the UI is currently laid out for a portrait frame. </summary>
        public bool IsPortrait => _portrait;

        /// <summary> Fires whenever <see cref="IsPortrait"/> changes - a rotation, or a desktop
        /// window resized across the breakpoint. </summary>
        public IObservable<bool> PortraitChanged => _portraitChanged;

        /// <summary> The lock currently applied to the device. On a platform that honours none, this
        /// is what WOULD be applied and reaches no engine API. </summary>
        public ScreenOrientationLock AppliedLock => _appliedLock;

        /// <summary> Which screen is live. Pushed by each screen's RootChildService on load and put
        /// back to <see cref="OrientationContext.Shell"/> on unload, exactly as the shortcut context
        /// is - between two screens the shell's answer is the live one. </summary>
        public void SetContext(OrientationContext context) => _context = context;

        /// <summary> Starts marking <paramref name="root"/> with the orientation class. </summary>
        public void Register(VisualElement root)
        {
            if (root == null) return;
            if (_roots.Contains(root)) return;

            _roots.Add(root);
            if (_portraitKnown) ApplyClasses(root, _portrait);
        }

        /// <summary> Stops touching <paramref name="root"/>. Its current classes are left as they
        /// are, matching <see cref="SafeAreaService.Unregister"/>. </summary>
        public void Unregister(VisualElement root)
        {
            if (root == null) return;
            _roots.Remove(root);
        }

        public void Tick()
        {
            var width = Screen.width;
            var height = Screen.height;
            if (width <= 0 || height <= 0) return;

            TickPortrait(width, height);

            // Settings are read from disk in RootEntryPoint.StartAsync, so the first few ticks can
            // precede them. Nothing below is worth guessing at with no settings in hand.
            if (_data.Settings == null) return;

            var kind = _controls.Platform;
            if (!OrientationMath.IsHonoured(kind))
            {
                // Nothing to actuate: a monitor has no orientation to be told. The resolved value is
                // still tracked so the state stays readable and a platform-kind change is honoured.
                _appliedLock = ScreenOrientationLock.Horizontal;
                return;
            }

            TickLock(width, height);
        }

        public void Dispose()
        {
            Restore();

            _portraitChanged.OnCompleted();
            _portraitChanged.Dispose();
            _roots.Clear();
        }

        #region The measured half

        private void TickPortrait(int width, int height)
        {
            var aspect = width / (float)height;
            var portrait = OrientationMath.ResolvePortrait(aspect, _portrait);

            if (_portraitKnown && portrait == _portrait) return;

            if (LogChanges)
            {
                BHLogger.Log<OrientationService>(
                    $"Orientation class: {(portrait ? PortraitClass : LandscapeClass)} " +
                    $"(screen {width}x{height}, aspect {aspect:0.###}, roots {_roots.Count})");
            }

            SetPortrait(portrait);
        }

        // Public for the tests and for that reason alone, which is the same call BuildSpecService's
        // second constructor makes: EditMode cannot vary Screen, so the only way to exercise the
        // class writing at all is to hand it the answer the measurement would have produced.

        /// <summary> Marks every registered root for this orientation and announces the change. </summary>
        public void SetPortrait(bool portrait)
        {
            if (_portraitKnown && portrait == _portrait) return;

            _portrait = portrait;
            _portraitKnown = true;

            foreach (var root in _roots)
                ApplyClasses(root, portrait);

            _portraitChanged.OnNext(portrait);
        }

        private static void ApplyClasses(VisualElement root, bool portrait)
        {
            root.EnableInClassList(PortraitClass, portrait);
            root.EnableInClassList(LandscapeClass, !portrait);
        }

        #endregion

        #region The actuated half

        private void TickLock(int width, int height)
        {
            var level = _data.ValidLevel
                ? _data.Level.Settings.Orientation
                : LevelOrientation.NotSpecified;

            var want = OrientationMath.ResolveLock(_context,
                _data.Settings.Interface.ScreenOrientation, level);

            if (!_lockApplied || want != _appliedLock)
            {
                Capture();
                ApplyLock(want);

                _appliedLock = want;
                _lockApplied = true;

                if (LogChanges)
                {
                    BHLogger.Log<OrientationService>(
                        $"Orientation lock: {want} (context {_context}, " +
                        $"setting {_data.Settings.Interface.ScreenOrientation}, level {level})");
                }
            }

            TickCalibration(width, height);
        }

        // HORIZONTAL IS AN AXIS, NOT A SIDE, and the four-flag quartet is the only way to say that.
        // Screen.orientation = ScreenOrientation.LandscapeLeft would pin the phone to one handedness,
        // so a player holding it the other way plays upside down with no way to fix it - and "turn
        // the phone over and keep playing" is the whole feature. AutoRotation constrained by the
        // permitted set says the axis and leaves both sides of it open.
        //
        // Enable before disable, always: the permitted set must never be momentarily empty, because
        // entering AutoRotation with nothing permitted leaves the device where it is with no way back.
        private static void ApplyLock(ScreenOrientationLock value)
        {
            switch (value)
            {
                case ScreenOrientationLock.Horizontal:
                    Screen.autorotateToLandscapeLeft = true;
                    Screen.autorotateToLandscapeRight = true;
                    Screen.autorotateToPortrait = false;
                    Screen.autorotateToPortraitUpsideDown = false;
                    break;

                case ScreenOrientationLock.Vertical:
                    Screen.autorotateToPortrait = true;
                    Screen.autorotateToPortraitUpsideDown = true;
                    Screen.autorotateToLandscapeLeft = false;
                    Screen.autorotateToLandscapeRight = false;
                    break;

                // Unlock is a WRITE, not a skip: it is what undoes a previous lock. That it happens
                // to be identical to what ProjectSettings.asset already ships is why Unlock is the
                // honest name for the game's behaviour before anything managed it.
                default:
                    Screen.autorotateToPortrait = true;
                    Screen.autorotateToPortraitUpsideDown = true;
                    Screen.autorotateToLandscapeLeft = true;
                    Screen.autorotateToLandscapeRight = true;
                    break;
            }

            Screen.orientation = ScreenOrientation.AutoRotation;
        }

        // TWO SIGNALS, AND NEITHER COVERS THE OTHER. InputSettings.compensateForScreenOrientation
        // rotates the sensor into screen space (see DeviceGyroDriver's own note), so an offset taken
        // in one orientation is wrong in another. A 90 degree turn swaps the screen size; a 180
        // degree flip within one axis inverts the compensation while leaving the size identical, and
        // only the orientation read-back sees that one. A spurious fire costs one recalibration,
        // which re-zeroes the tilt where the phone is right now - a real cost mid-lean, and still
        // strictly better than an offset the rotation has already invalidated.
        //
        // Not ResetSession: that also clears recency and every driver's gesture state, and a rotation
        // is no reason for a pad used a second ago to stop leading.
        private void TickCalibration(int width, int height)
        {
            var size = new Vector2Int(width, height);
            var orientation = Screen.orientation;

            var known = _orientationKnown;
            var moved = size != _screenSize || orientation != _screenOrientation;

            _screenSize = size;
            _screenOrientation = orientation;
            _orientationKnown = true;

            if (!known || !moved) return;

            _controls.RecalibrateGyro();
        }

        #endregion

        #region Capture and restore

        // Read once, before anything is written - a second capture would record this service's own
        // last write as if the platform had authored it. Without the restore, an orientation written
        // during a Play mode session outlives it in the Editor.
        private void Capture()
        {
            if (_captured) return;

            _orientationBefore = Screen.orientation;
            _portraitBefore = Screen.autorotateToPortrait;
            _portraitUpsideDownBefore = Screen.autorotateToPortraitUpsideDown;
            _landscapeLeftBefore = Screen.autorotateToLandscapeLeft;
            _landscapeRightBefore = Screen.autorotateToLandscapeRight;

            _captured = true;
        }

        /// <summary> Puts back the orientation the platform held before the first lock was applied. </summary>
        public void Restore()
        {
            if (!_captured) return;

            Screen.autorotateToPortrait = _portraitBefore;
            Screen.autorotateToPortraitUpsideDown = _portraitUpsideDownBefore;
            Screen.autorotateToLandscapeLeft = _landscapeLeftBefore;
            Screen.autorotateToLandscapeRight = _landscapeRightBefore;
            Screen.orientation = _orientationBefore;

            _captured = false;
            _lockApplied = false;
        }

        #endregion
    }
}