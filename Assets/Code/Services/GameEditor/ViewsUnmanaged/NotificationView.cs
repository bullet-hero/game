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

        public NotificationView(UserLogger logger, UserLoggerSettings loggerSettings,
            EditorSettings editorSettings, VisualElement root) : base(root)
        {
            _logger = logger;
            _loggerSettings = loggerSettings;
            _editorSettings = editorSettings;

            _disposables = new CompositeDisposable(8);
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
        }

        private async void Add(UserLogger.Entry entry)
        {
            var message = _editorSettings.ConsoleMessageTemplate.Instantiate();
            var button = message.Q<Button>();
            button.text = entry.GetNotifyText(_loggerSettings);

            var cts = new CancellationTokenSource();
            var disposable = button.SubscribeCallback((EventCallback<ClickEvent>)ClickHandler);
            Root.Add(message);

            try
            {
                await UniTask.WaitForSeconds(_editorSettings.ConsoleMessageExistTime, cancellationToken: cts.Token);
            }
            catch (OperationCanceledException) { }
            finally
            {
                Root.Remove(message);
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