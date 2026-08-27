using System.Threading;
using BH.Services.Root.Services.Bots;
using BH.Services.Shared.Progress;
using Cysharp.Threading.Tasks;

namespace BH.Services.Game.Services
{
    // THE ONE PLACE A BAKE AND A LOADING SCREEN MEET, and it is four lines because that is the whole
    // contact between them. GamePlayer, where the bake lives, is three layers below anything that
    // knows a screen exists; LoadingScreenService, which owns the screen, knows nothing about
    // clearance grids. This adapts one to the other and holds no state of its own.
    //
    // IT IS NOT A DI SINGLETON. A prebake happens once per launch, from one method, and lives exactly
    // as long as that method - so it is constructed there and dropped there. Registering it would
    // give it a lifetime it has no use for and a second way to reach it that nothing needs.
    //
    // YIELDING RESUMES ON THE NEXT Update, not after a fixed number of frames: the bake must come
    // back as soon as the frame it gave up has been drawn, and every frame it does not resume on is a
    // frame the player waits through for nothing. The token is what a Cancel press arrives as - it
    // throws out of the await, and the driver's own catch turns that into "no route", which is
    // "the player steers".
    //
    // THE BUDGET IS THE HOST'S NUMBER, NOT THE BOT'S, which is why it is a const here rather than a
    // field on WarmBotSettings. It does not change what any bake computes or how good the answer is -
    // it decides how responsive the WAIT feels, which is a property of the screen the wait is drawn
    // on. Eight milliseconds leaves most of a 60 Hz frame for the spinner and the button; raising it
    // makes the bake finish marginally sooner and the screen visibly stutter.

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
