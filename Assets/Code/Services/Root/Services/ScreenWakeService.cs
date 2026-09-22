using System;
using BH.Services.Root.Models;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.Root.Services
{
    // A LEVEL IS THE ONE THING THIS GAME DOES THAT LOOKS IDLE TO THE OS. Android and iOS both dim
    // and then lock the display on an inactivity timer counted in touches, and a run produces almost
    // none of those - a stick held still emits nothing, and a bot run emits nothing at all. The
    // player watches the screen go dark mid-level, which is the failure every video player solves
    // the same way: hold the display awake for as long as something is actually playing.
    //
    // A LEVEL HOLDS THE SCREEN, NOT A SCREEN OF THE GAME. Menus, a paused level and an editor
    // sitting on a frame all want the system timeout back - the phone is in a pocket or on a desk,
    // and a game that never let the display sleep would be a battery bug rather than a feature. So
    // the gate is `PlayData.LevelPlaying`, which is true in the Game screen, in the editor's preview
    // and under a bot alike, and false the moment playback pauses.
    //
    // WRITTEN ONLY ON A CHANGE, for both halves of the reason: `Screen.sleepTimeout` is a native
    // setter this would otherwise reach every frame, and it is a global the OS owns - so Dispose
    // puts `SystemSetting` back rather than whatever this service last wrote, and a session that
    // ended mid-level cannot leave a phone awake behind it.

    /// <summary> Holds the display awake while a level is actually playing, and hands the system
    /// timeout back everywhere else. </summary>
    public class ScreenWakeService : ITickable, IDisposable
    {
        private readonly PlayData _playData;

        private bool _held;

        public ScreenWakeService(PlayData playData) => _playData = playData;

        /// <summary> Whether the display is currently being held awake by this service. </summary>
        public bool Held => _held;

        public void Tick()
        {
            var hold = _playData.LevelPlaying;
            if (hold == _held) return;

            _held = hold;
            Screen.sleepTimeout = hold ? SleepTimeout.NeverSleep : SleepTimeout.SystemSetting;
        }

        public void Dispose()
        {
            if (!_held) return;

            _held = false;
            Screen.sleepTimeout = SleepTimeout.SystemSetting;
        }
    }
}
