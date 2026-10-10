using System;
using System.Threading;
using BH.Services.GameEditor.Settings;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Shared.Extensions;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    public class NotificationView : View
    {
        private readonly UserLogger _logger;
        private readonly UserLoggerSettings _loggerSettings;
        private readonly EditorSettings _editorSettings;

        private readonly CompositeDisposable _disposables;

        // A notification outlives its message and sits for ConsoleMessageExistTime, so leaving the editor
        // meanwhile is ordinary: the wait must end (or teardown races an uncancelled timer) and the takedown
        // must survive a Root that no longer parents the message.
        private readonly CancellationTokenSource _lifetime;

        public NotificationView(UserLogger logger, UserLoggerSettings loggerSettings,
            EditorSettings editorSettings, VisualElement root) : base(root)
        {
            _logger = logger;
            _loggerSettings = loggerSettings;
            _editorSettings = editorSettings;

            _disposables = new CompositeDisposable(8);
            _lifetime = new CancellationTokenSource();
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _logger.OnLogged.Subscribe(Add).AddTo(_disposables);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();

            _lifetime.Cancel();
            _lifetime.Dispose();
        }

        // The panel releases its elements BEFORE app teardown (Unity 6.6): a teardown error line then throws
        // from an async void, is reported as a fresh line and returns here - a loop
        // ErrorReportService._reporting cannot close. `resourcesReleased` is the engine's own condition.

        private async void Add(UserLogger.Entry entry)
        {
            if (Root.resourcesReleased) return;

            var message = _editorSettings.Templates.ConsoleMessage.Instantiate();
            var button = message.Q<Button>();
            button.text = entry.GetNotifyText(_loggerSettings, _logger.Text);

            var cts = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
            var disposable = button.SubscribeCallback((EventCallback<ClickEvent>)ClickHandler);
            Root.Add(message);

            try
            {
                await UniTask.WaitForSeconds(_editorSettings.Console.MessageExistTime, cancellationToken: cts.Token);
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                // Not Root.Remove: that throws if the message is no longer Root's child, which is
                // exactly what leaving the editor mid-notification produces. RemoveFromHierarchy
                // detaches it from whatever holds it and does nothing when nothing does.
                message.RemoveFromHierarchy();
                disposable?.Dispose();
                cts.Dispose();
            }

            return;

            void ClickHandler(ClickEvent evt)
            {
                // ReSharper disable once AccessToDisposedClosure
                cts.Cancel();
            }
        }
    }
}