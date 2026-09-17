using System;
using System.Text;
using System.Threading;
using BH.Services.Root.Models;
using BH.Shared.Collections;
using Cysharp.Threading.Tasks;
using UniRx;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.Root.Services
{
    // THE REPORT ITSELF IS ENGLISH, deliberately, and only the BUTTONS around it are translated
    // (ErrorView). A crash report is read by whoever fixes the crash, next to a stack trace that is
    // English whatever the player's language is - so the header lines this adds around it stay in
    // the same language as the frames they describe.

    // Root-level, app-wide crash/error catcher - registered first in RootScope so it's hooked
    // before any other system has a chance to throw (see RootScope.Configure). Wires all three
    // exception sources a Unity game can actually produce:
    //  - Application.logMessageReceived (LogType.Exception) - Unity's own auto-caught exceptions
    //    from engine callbacks (Update/Awake/...), main-thread-safe by contract.
    //  - AppDomain.CurrentDomain.UnhandledException - last-resort .NET hook, mainly reachable from
    //    a manually created background Thread; NOT guaranteed main-thread, so it's marshalled onto
    //    the captured SynchronizationContext before building/publishing a report.
    //  - UniTaskScheduler.UnobservedTaskException - an async UniTask faulted and nobody
    //    awaited/observed it; already main-thread-dispatched by UniTask itself.
    // Deliberate scope note: LogType.Exception also fires for a handled/recoverable
    // Debug.LogException/BHLogger.LogException call (Unity doesn't distinguish "auto-caught" from
    // "deliberately logged" at this layer) - call sites that catch-and-continue should log via
    // BHLogger.LogError instead, or this screen pops for a non-fatal, already-handled error.
    public class ErrorReportService : IInitializable, IDisposable
    {
        private readonly UserLogger _userLogger;
        private readonly Subject<ErrorReport> _onError = new();

        public IObservable<ErrorReport> OnError => _onError;

        private SynchronizationContext _mainThreadContext;

        // Own rolling window of every Application.logMessageReceived line since launch (capped at
        // UserLoggerSettings.MaxReportEntries), NOT UserLogger's buffer - UserLogger only ever
        // receives entries from explicit Debug/Info/Warn/Error/Fatal/Trace calls (mainly the
        // GameEditor toast/notification UI), so on a Menu/Game session where nothing calls it,
        // its buffer stays empty and GetRecentLogText() has nothing to report. This buffer instead
        // mirrors the actual Debug.Log/BHLogger firehose every script already produces, which is
        // what "every log since launch" has to mean in practice.
        private readonly CircularBuffer<string> _recentLog;

        public ErrorReportService(UserLogger userLogger, UserLoggerSettings userLoggerSettings)
        {
            _userLogger = userLogger;
            _recentLog = new CircularBuffer<string>(Math.Max(1, userLoggerSettings.MaxReportEntries));
        }

        public void Initialize()
        {
            _mainThreadContext = SynchronizationContext.Current;

            Application.logMessageReceived += OnUnityLog;
            AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
            UniTaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
        }

        public void Dispose()
        {
            Application.logMessageReceived -= OnUnityLog;
            AppDomain.CurrentDomain.UnhandledException -= OnUnhandledException;
            UniTaskScheduler.UnobservedTaskException -= OnUnobservedTaskException;

            _onError.Dispose();
        }

        private void OnUnityLog(string condition, string stackTrace, LogType type)
        {
            RecordLog(condition, type);

            if (type != LogType.Exception) return;
            Report(ErrorSource.Exception, condition, stackTrace);
        }
        private void RecordLog(string condition, LogType type)
        {
            if (_recentLog.IsFull) _recentLog.Dequeue();
            _recentLog.Enqueue($"[{DateTime.Now:HH:mm:ss}] [{type}] {condition}");
        }

        private void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            var exception = e.ExceptionObject as Exception;
            var message = exception?.Message ?? e.ExceptionObject?.ToString() ?? "Unknown unhandled exception";
            var stackTrace = exception?.StackTrace ?? string.Empty;

            if (_mainThreadContext != null)
                _mainThreadContext.Post(_ => Report(ErrorSource.UnhandledException, message, stackTrace), null);
            else
                Report(ErrorSource.UnhandledException, message, stackTrace);
        }

        private void OnUnobservedTaskException(Exception exception)
        {
            Report(ErrorSource.UnobservedTaskException, exception.Message, exception.StackTrace);
        }

        // REPORTING IS ITSELF CAPABLE OF RAISING THE EXCEPTION IT REPORTS, and without this guard that
        // is an unbounded loop rather than one extra line: `_userLogger.Fatal` reaches every log
        // surface, a surface writing into a UI tree whose resources are already released throws, and
        // that throw comes straight back here through `Application.logMessageReceived`. On the way out
        // of play mode it turned a handful of teardown errors into tens of them (`NotificationView`
        // being the surface, see its own header). The window covers the PUBLICATION only - `RecordLog`
        // still records every line, so a report raised later still carries what happened during one.
        private bool _reporting;

        private void Report(ErrorSource source, string message, string stackTrace)
        {
            if (_reporting) return;
            _reporting = true;

            try
            {
                var time = DateTime.UtcNow;
                var fullText = BuildReportText(source, message, stackTrace, time);

                _userLogger.Fatal(message);
                _onError.OnNext(new ErrorReport(source, message, stackTrace, time, fullText));
            }
            finally
            {
                _reporting = false;
            }
        }

        private readonly StringBuilder _builder = new(4096);

        private string BuildReportText(ErrorSource source, string message, string stackTrace, DateTime time)
        {
            _builder.Clear();

            _builder.Append('[').Append(source).Append("] ").Append(time.ToLocalTime()).AppendLine();
            _builder.Append("App: ").Append(Application.productName).Append(' ').Append(Application.version)
                .Append(" (").Append(Application.platform).Append(')').AppendLine();
            _builder.Append("Device: ").Append(SystemInfo.deviceModel)
                .Append(", OS: ").Append(SystemInfo.operatingSystem).AppendLine();
            _builder.AppendLine();

            _builder.AppendLine(message);
            if (!string.IsNullOrEmpty(stackTrace))
                _builder.AppendLine(stackTrace);

            _builder.AppendLine();
            _builder.AppendLine("--- Recent log ---");
            foreach (var line in _recentLog)
                _builder.AppendLine(line);

            return _builder.ToString();
        }
    }
}