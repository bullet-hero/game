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

        // A notification outlives the message that raised it by design - it sits on screen for
        // ConsoleMessageExistTime and then takes itself down. Leaving the editor in the meantime is
        // therefore ordinary, not an edge case, and both halves of it have to be handled: the wait
        // has to end (or the scope's teardown is racing a timer nobody cancels), and the takedown
        // has to survive a Root that no longer parents the message.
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

        // THE PANEL RELEASES ITS ELEMENTS BEFORE THE APP'S OWN TEARDOWN RUNS (Unity 6.6, exiting play
        // mode), so a line logged DURING teardown - and every teardown error is one, through
        // `ErrorReportService` - arrives at a Root that can no longer be written to. Adding to it
        // throws out of an `async void`, which the runtime posts to the synchronization context and
        // Unity logs as a fresh exception, which is reported as a fresh line, which arrives here
        // again. That is the loop that turned a handful of teardown errors into tens; the guard on the
        // reporting side (`ErrorReportService._reporting`) cannot close it, since the rethrow lands a
        // frame later, outside the report it came from. `resourcesReleased` is exactly the condition
        // the engine itself throws on.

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