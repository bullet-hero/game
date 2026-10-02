using System;
using BH.Core.Services;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.Root.Services
{
    // FOCUS LOSS IS THE LAST MOMENT A PHONE GUARANTEES. A setting the player changes is written by
    // FileLoaderService.DebounceSave half a second later, and Android may kill a backgrounded app
    // without another frame - so leaving the game right after a change used to lose it, and the
    // next launch read the file as it was before. Losing focus is what backgrounding looks like from
    // here (it precedes OnApplicationPause on every platform that has one), and quitting is the
    // desktop's equivalent; both write whatever is still waiting, synchronously, while the process
    // is certainly alive.
    //
    // A desktop alt-tab flushes too. That costs one early write of a file that was about to be
    // written anyway, which is cheaper than a second rule for which focus loss counts.

    /// <summary> Writes a pending debounced save when the app loses focus or quits. </summary>
    public sealed class PendingSaveFlushService : IInitializable, IDisposable
    {
        private readonly FileLoaderService _fileLoader;

        public PendingSaveFlushService(FileLoaderService fileLoader)
        {
            _fileLoader = fileLoader;
        }

        public void Initialize()
        {
            Application.focusChanged += OnFocusChanged;
            Application.quitting += OnQuitting;
        }

        public void Dispose()
        {
            Application.focusChanged -= OnFocusChanged;
            Application.quitting -= OnQuitting;
        }

        private void OnFocusChanged(bool focused)
        {
            if (!focused) _fileLoader.FlushPendingBlocking();
        }

        private void OnQuitting() => _fileLoader.FlushPendingBlocking();
    }
}
