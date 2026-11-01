using System;
using System.Collections.Generic;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer.Unity;
using BH.Services.Shared.Audio;

namespace BH.Services.Shared.Progress
{
    // ONE SLOT, AND REFUSING IS THE FEATURE: a second caller is dropped (the author pressed twice).
    // The gate sits in the SERVICE, not only on buttons: Ctrl+S and the palette reach EditorService directly.
    // It also ticks every spinner from one angle so they cannot drift. Why: Progress/AGENTS.md

    /// <summary> The single busy slot every level write goes through, and the clock its spinners run on. </summary>
    public class BusyGateService : ITickable, IDisposable
    {
        /// <summary> Degrees per second the busy spinners turn at. </summary>
        private const float SpinnerDegreesPerSecond = 300f;

        private readonly Subject<bool> _changed = new();
        private readonly List<VisualElement> _spinners = new();

        private readonly AppAudioService _audio;

        private Slot _slot;
        private bool _disposed;

        // Optional because ten test fixtures do `new BusyGateService()` and cannot build an AppAudioService
        // (GameObject + AudioSource pool); null means the refusal is inaudible.
        public BusyGateService(AppAudioService audio = null)
        {
            _audio = audio;
        }

        /// <summary> True while the slot is taken. </summary>
        public bool IsBusy => _slot != null;

        /// <summary> Fires on every transition, never twice on the same value. </summary>
        public IObservable<bool> Changed => _changed;

        /// <summary> The angle every busy spinner draws itself at, in degrees. </summary>
        public float SpinnerAngle { get; private set; }

        /// <summary> Takes the slot, or returns false when something else already holds it. Dispose the
        /// handle to release it - a `using` is the intended shape. </summary>
        public bool TryEnter(out IDisposable slot)
        {
            if (_disposed || IsBusy)
            {
                // Only a BUSY refusal sounds: a disposed gate is a torn-down session with nobody listening.
                if (IsBusy) _audio?.PlayUi(UiSound.Error);

                slot = null;
                return false;
            }

            _slot = new Slot(this);
            slot = _slot;
            _changed.OnNext(true);
            return true;
        }

        /// <summary> Turns <paramref name="element"/> while the slot is taken. Dispose to stop. </summary>
        public IDisposable RegisterSpinner(VisualElement element)
        {
            _spinners.Add(element);
            return Disposable.Create(() => _spinners.Remove(element));
        }

        public void Tick()
        {
            if (!IsBusy) return;

            // Unscaled, because the editor pauses playback and the game may be time-scaled to zero
            // behind a loading screen - neither says anything about whether a file is still being
            // written.
            SpinnerAngle = Mathf.Repeat(SpinnerAngle + SpinnerDegreesPerSecond * Time.unscaledDeltaTime, 360f);

            var rotate = new StyleRotate(new Rotate(new Angle(SpinnerAngle, AngleUnit.Degree)));
            foreach (var spinner in _spinners)
                spinner.style.rotate = rotate;
        }

        // A slot OUTLIVES this service (quit mid-write): the operation's `finally` releases after Dispose,
        // against a disposed Subject. Cancellation cannot help: a dead gate refuses entry, ignores release.

        /// <summary> Kills the gate: no slot is handed out after this, and releasing one is silent. </summary>
        public void Dispose()
        {
            _disposed = true;
            _slot = null;
            _spinners.Clear();
            _changed.Dispose();
        }

        private void Release(Slot slot)
        {
            if (_disposed) return;

            // A stale handle disposed after the slot moved on must not free somebody else's slot, which
            // is the one way a second write could still start while the first is running.
            if (_slot != slot) return;

            _slot = null;
            SpinnerAngle = 0f;
            _changed.OnNext(false);
        }

        private sealed class Slot : IDisposable
        {
            private BusyGateService _owner;

            public Slot(BusyGateService owner) => _owner = owner;

            public void Dispose()
            {
                if (_owner == null) return;

                _owner.Release(this);
                _owner = null;
            }
        }
    }
}
