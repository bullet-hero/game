using System;

namespace BH.Services.Root.Models
{
    public enum ErrorSource : byte
    {
        /// <summary> Unity's own LogType.Exception - either a genuinely uncaught exception
        /// propagated out of an engine callback, or a deliberate Debug.LogException/BHLogger.LogException
        /// call (the two are indistinguishable at this layer, see ErrorReportService) </summary>
        Exception = 0,
        /// <summary> AppDomain.CurrentDomain.UnhandledException - last-resort .NET hook,
        /// mainly reachable from an unobserved exception on a manually created background thread </summary>
        UnhandledException = 1,
        /// <summary> UniTaskScheduler.UnobservedTaskException - an async UniTask faulted
        /// and nobody awaited/observed the exception </summary>
        UnobservedTaskException = 2,
    }

    public readonly struct ErrorReport
    {
        public readonly ErrorSource Source;
        public readonly string Message;
        public readonly string StackTrace;
        public readonly DateTime Time;
        public readonly string FullText;

        public ErrorReport(ErrorSource source, string message, string stackTrace, DateTime time, string fullText)
        {
            Source = source;
            Message = message;
            StackTrace = stackTrace;
            Time = time;
            FullText = fullText;
        }
    }
}
