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
    // Actuation (phone: tell the device an axis) and measurement (everywhere: mark the panel portrait or
    // landscape) never meet; writes are gated and boot is the first tick, by design.
    // Why: Docs/Architecture/SCREEN_ORIENTATION.md. Sibling of SafeAreaService, same Register/Unregister.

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

        // One line per change with every input: "nothing rotated" has four look-alike causes.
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
        }

        // An AXIS, never a side (LandscapeLeft would pin a handedness): the autorotate quartet.
        // Enable before disable - the permitted set must never be empty. See SCREEN_ORIENTATION.md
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