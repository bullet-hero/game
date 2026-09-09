using System;
using System.Collections.Generic;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer.Unity;
using BH.Services.Shared.Audio;

namespace BH.Services.Shared.Progress
{
    // ONE SLOT, AND REFUSING IS THE FEATURE. Every write path into a level - Save, SaveLevelAs,
    // SaveMetaAs, Delete, LoadLevelAsync, CreateLevelAsync - used to be an `async void` with no
    // re-entrancy guard at all, so two Ctrl+S in a row started two concurrent `File.WriteAllBytesAsync`
    // calls against the same path. `TryEnter` returning false is what a second caller gets, and it is
    // meant to be dropped silently: the author pressed the same button twice, they did not ask for a
    // second save.
    //
    // The gate has to sit in the SERVICE and not only on the buttons. A disabled button says nothing to
    // `ShortcutId.EditorSave` (Ctrl+S) or to the command palette, both of which reach `EditorService`
    // without touching one.
    //
    // Ticking here rather than in each spinner is what keeps a busy button from needing its own
    // `ITickable` registration: this service is already app-wide, it already knows when anything is
    // running, and it drives every spinner from one angle so they cannot drift apart on screen.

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

        // THE AUDIO SERVICE IS OPTIONAL BECAUSE THE TESTS CONSTRUCT THIS DIRECTLY. Ten fixtures in
        // Services.Shared.Tests do `new BusyGateService()`, and none of them can build an
        // AppAudioService - it owns a GameObject and a pool of AudioSources. VContainer fills the
        // parameter in a real session; a null one means the refusal is simply inaudible, which is
        // exactly what it was before.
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
                // THE REFUSAL IS NO LONGER SILENT, and that is the one thing this whole feature was
                // most worth having. "Dropped silently" was right about not starting a second save
                // and wrong about saying nothing at all: an author pressing Save twice got no save
                // and no answer, which is indistinguishable from a button that does not work. Only
                // a BUSY refusal sounds - a disposed gate is a torn-down session, and nobody is
                // listening for an answer to a press that arrived after it.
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

        // A SLOT OUTLIVES THIS SERVICE, and quitting mid-write is how. Every write path holds its
        // handle inside a `using`, so the root scope disposes this while `CreateLevelAsync` is still
        // suspended, and the operation's `finally` runs afterwards - against a disposed Subject, which
        // UniRx answers with an ObjectDisposedException thrown out of an `async void`. Cancellation
        // cannot help: a `finally` runs on every unwind, normal or cancelled or faulted. So the gate
        // has to survive its own death instead - a dead gate has nobody left to tell, so releasing
        // into one is a silent no-op and entering one is a refusal.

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