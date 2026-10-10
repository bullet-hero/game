using System.Threading;
using BH.Services.Root.Services.Bots;
using BH.Services.Shared.Progress;
using Cysharp.Threading.Tasks;

namespace BH.Services.Game.Services
{
    // The one contact between a bake (GamePlayer) and the loading screen (Services.Shared); holds no state
    // and is not a DI singleton. Yielding resumes on the next Update. The budget is the HOST's number: it
    // sets how responsive the wait feels, not what a bake computes (8 ms leaves most of a 60 Hz frame).

    /// <summary> Reports a bot's prebake to the loading screen and hands it back frames. </summary>
    public sealed class LoadingBotPrebakeHost : IBotPrebakeHost
    {
        /// <summary> How long one slice of a bake may take before the frame is handed back. </summary>
        private const double SliceMs = 8d;

        private readonly LoadingScreenService _loading;

        public LoadingBotPrebakeHost(LoadingScreenService loading) => _loading = loading;

        public double FrameBudgetMs => SliceMs;

        public void ReportProgress(float normalized) => _loading.ReportProgress(normalized);

        public UniTask YieldFrame(CancellationToken token)
            => UniTask.Yield(PlayerLoopTiming.Update, token);
    }
}
