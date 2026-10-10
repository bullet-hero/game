using System;
using BH.Services.Root.Models;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.Root.Services
{
    // A level looks idle to the OS (a held stick emits no touches), so the display is held awake while
    // PlayData.LevelPlaying - not in menus, a paused level or a still editor frame. Written only on a
    // change; Dispose restores SystemSetting, not the last write, since sleepTimeout is OS-global.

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
