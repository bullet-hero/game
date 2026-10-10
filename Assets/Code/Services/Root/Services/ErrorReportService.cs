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
    // The report itself is English on purpose (read next to an English stack trace); only ErrorView's
    // buttons are translated.

    // Registered first in RootScope. Hooks logMessageReceived (Exception), AppDomain UnhandledException
    // and UniTask's UnobservedTaskException. Handled Debug.LogException also lands here: catch-and-continue
    // sites must log via BHLogger.LogError, or this screen pops for a non-fatal error.
    public class ErrorReportService : IInitializable, IDisposable
    {
        private readonly UserLogger _userLogger;
        private readonly Subject<ErrorReport> _onError = new();

        public IObservable<ErrorReport> OnError => _onError;

        private SynchronizationContext _mainThreadContext;

        // Own window of every log line since launch: UserLogger's buffer only fills from explicit calls
        // and stays empty outside GameEditor.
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

        // Re-entrancy guard: _userLogger.Fatal reaches surfaces that throw once their UI is released, and
        // that throw returns here via logMessageReceived. Covers publication only; RecordLog still records.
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