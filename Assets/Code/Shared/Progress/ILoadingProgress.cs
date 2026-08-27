using System;

namespace BH.Shared.Progress
{
    // THE CONTRACT LIVES HERE, THE IMPLEMENTATION DOES NOT, and the split is forced rather than
    // stylistic: the `Reading` and `Validating` stages are born in `Core`'s `LevelLoaderService`, and
    // `Core` cannot reference `Services.Shared` - the layers run bottom-up. So the two members `Core`
    // actually needs sit in the assembly everything already references, while the state a screen reads
    // back (`IsActive`, the change event) stays up in `Services.Shared`'s `LoadingScreenService`.
    //
    // Reporting a stage is ADVISORY: it never blocks, never throws, and a caller with no screen behind
    // it is a no-op. That is what lets `Core` report unconditionally without knowing whether anything
    // is listening.
    //
    // One stage is honest about being slow rather than hidden: `Building` is main-thread bound
    // (NativeCollections plus the mesh/texture registries), so the spinner stops moving there while it
    // keeps moving through `Reading` and `Validating`, which run on the thread pool.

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
