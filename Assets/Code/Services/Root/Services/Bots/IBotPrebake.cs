using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace BH.Services.Root.Services.Bots
{
    // AN OPTIONAL CAPABILITY, NOT A SECOND HALF OF IBotDriver, and the split is the same one that
    // file's own header argues for. Every bot must be tellable that the level moved and askable for
    // one frame of input; only SOME bots have anything to do before the run. Putting PrepareAsync on
    // the contract would make the reflex bot - which knows nothing about a level until it plays it -
    // implement an empty method to say so, and would invite the next bot to do work there because the
    // hook exists rather than because it needs one.
    //
    // BotService is what asks: it resolves a kind to a driver and type-checks. A kind that does not
    // implement this costs one `is`, and nothing above ever learns which kinds do.
    //
    // IT IS ASKED EXACTLY ONCE PER RUN, from Services.Game's GameEntryPoint, between the level being
    // built and the game screen being shown. That placement is what makes "the warm bot bakes in
    // normal play only" a structural fact rather than a flag somebody could forget to check: the
    // editor's own preview never goes through that entry point at all.

    /// <summary> A bot with work to do before the run, given the chance to do it. </summary>
    public interface IBotPrebake
    {
        /// <summary> Works out whatever this bot needs before the level starts. Cancellation is the
        /// PLAYER abandoning the wait, so it must leave the driver in a state that simply declines
        /// rather than one that half-plays. </summary>
        UniTask PrepareAsync(IBotPrebakeHost host, CancellationToken token);
    }

    // WHY A HOST INTERFACE RATHER THAN THE LOADING SERVICE ITSELF: the work happens in GamePlayer,
    // which is three layers below anything that knows a loading screen exists. This is the whole
    // surface a bake needs of the world it is running in - how far along it is, and whether it may
    // spend more of this frame - so GamePlayer never learns about UI and the host never learns about
    // grids.

    // THE BUDGET IS NOT ON THIS INTERFACE, AND THAT IS DELIBERATE. A prebake is main-thread bound -
    // jobs and native collections - so it has to hand the frame back often enough that the loading
    // screen keeps animating and the cancel button keeps answering. But WHERE inside its own work it
    // may stop is a question only the bake can answer, so it takes the number and times its own
    // slice; a `HasFrameBudget` here would have the host interrupting a phase mid-step.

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
