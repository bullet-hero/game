using System;
using System.Threading;

namespace BH.Services.Shared.Audio
{
    // Held by the MCP bridge around every AI call: what the AI makes the editor do (an undo, a save, a
    // refusal) is no press of the author's, and a run of calls is a volley. Why: INTERFACE_SOUND.md

    /// <summary> Holds every interface sound silent while any handle is open; handles nest. Level audio and
    /// the editor's resource previews are not interface sounds and are not touched. </summary>
    public sealed class UiSoundSilence
    {
        private int _holds;

        /// <summary> True while at least one handle is open. </summary>
        public bool IsHeld => Volatile.Read(ref _holds) > 0;

        /// <summary> Silences interface sounds until the handle is disposed. </summary>
        public IDisposable Hold()
        {
            Interlocked.Increment(ref _holds);
            return new Handle(this);
        }

        private sealed class Handle : IDisposable
        {
            private UiSoundSilence _owner;

            public Handle(UiSoundSilence owner) => _owner = owner;

            public void Dispose()
            {
                var owner = Interlocked.Exchange(ref _owner, null);
                if (owner != null) Interlocked.Decrement(ref owner._holds);
            }
        }
    }
}
