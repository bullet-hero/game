using System;

namespace BH.Shared.Progress
{
    /// <summary> The <see cref="ILoadingProgress"/> nothing is listening to: for tests, and for any
    /// caller constructed outside the container. </summary>
    public sealed class NullLoadingProgress : ILoadingProgress, IDisposable
    {
        public static readonly NullLoadingProgress Instance = new();

        public IDisposable Begin(LoadingStage stage) => this;
        public void Report(LoadingStage stage) { }
        public void ReportProgress(float normalized) { }
        public void Dispose() { }
    }
}
