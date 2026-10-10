using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace BH.Services.Root.Services.Bots
{
    // An optional capability beside IBotDriver, not on it: the reflex bot would implement an empty
    // method. Asked once per run by Services.Game's GameEntryPoint, so the warm bake happens in
    // normal play only. Docs/Bots/README.md "IBotPrebake and the loading screen".

    /// <summary> A bot with work to do before the run, given the chance to do it. </summary>
    public interface IBotPrebake
    {
        /// <summary> Works out whatever this bot needs before the level starts. Cancellation is the
        /// PLAYER abandoning the wait, so it must leave the driver in a state that simply declines
        /// rather than one that half-plays. </summary>
        UniTask PrepareAsync(IBotPrebakeHost host, CancellationToken token);
    }

    // A host interface because the bake runs in GamePlayer, three layers below any loading screen.

    // No HasFrameBudget here: only the bake knows where it may stop, so it times its own slice from the
    // number it is given.

    /// <summary> What a prebake reports to and yields to while it runs. </summary>
    public interface IBotPrebakeHost
    {
        /// <summary> How far the bake has got, in [0, 1]. </summary>
        void ReportProgress(float normalized);

        /// <summary> How long one slice of work may take before the frame is handed back. </summary>
        double FrameBudgetMs { get; }

        /// <summary> Gives the frame back and resumes on the next one. </summary>
        UniTask YieldFrame(CancellationToken token);
    }

    /// <summary> The host for a bake nobody is watching: one long slice, no progress, no yielding.
    /// For tests, and for any caller constructed outside the container. </summary>
    public sealed class NullBotPrebakeHost : IBotPrebakeHost
    {
        public static readonly NullBotPrebakeHost Instance = new();

        public void ReportProgress(float normalized)
        {
        }

        public double FrameBudgetMs => double.MaxValue;

        public UniTask YieldFrame(CancellationToken token) => UniTask.CompletedTask;
    }

    /// <summary> Marks a driver that never finished a bake, so the reason can be told apart from
    /// "the bake found nothing". </summary>
    public enum BotPrebakeOutcome
    {
        /// <summary> Never asked, or asked and had nothing to do. </summary>
        None = 0,

        /// <summary> Ran to the end and produced something the bot will play. </summary>
        Ready = 1,

        /// <summary> The player abandoned the wait. The bot declines and they steer. </summary>
        Cancelled = 2,

        /// <summary> It ran and could not produce anything usable. The bot declines. </summary>
        Failed = 3,
    }
}
