using System;

namespace BH.Shared.Progress
{
    // The contract lives here because Core's LevelLoaderService births the Reading/Validating stages and
    // Core cannot reference Services.Shared. Reporting is advisory: it never blocks or throws, and with
    // no screen behind it it is a no-op. Building is main-thread bound, so the spinner stops there.

    /// <summary> Reports which stage of a long-running level operation is currently running. </summary>
    public interface ILoadingProgress
    {
        /// <summary> Opens a loading session at <paramref name="stage"/>; disposing it closes that one.
        /// Sessions nest by counting - an inner call only changes the stage, so the screen shown for
        /// the outer one never blinks between two steps of the same operation. </summary>
        IDisposable Begin(LoadingStage stage);

        /// <summary> Moves the open session to another stage. Does nothing when none is open. </summary>
        void Report(LoadingStage stage);

        /// <summary> How far the current stage has got, in [0, 1]. A NEGATIVE value means the stage
        /// has no honest number - which is what every stage but one reports, by never calling
        /// this at all. </summary>
        void ReportProgress(float normalized);
    }
}
