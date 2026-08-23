using System.Collections.Generic;
using System.Linq;
using BH.Core.Models;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Shared.Extensions;
using BH.Shared.Logging;
using SimpleUITK;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    public class LogView : View
    {
        private readonly UserLogger _logger;
        private readonly UserLoggerSettings _loggerSettings;

        private readonly Button _options;
        private readonly Button _clear;
        private readonly ListView _logList;
        
        private readonly List<UserLogger.Entry> _entries;
        
        private readonly CompositeDisposable _disposables;
        
        public LogView(UserLogger logger, UserLoggerSettings loggerSettings, VisualElement root) : base(root)
        {
            _logger = logger;
            _loggerSettings = loggerSettings;

            _options = Root.Q<Button>("options");
            _clear = Root.Q<Button>("clear");
            _logList = Root.Q<ListView>("log-list");

            _entries = new List<UserLogger.Entry>(loggerSettings.Capacity);
            
            _logList.bindItem = BindItem;
            _logList.unbindItem = UnbindItem;
            _logList.itemsSource = _entries;
            _logList.selectionChanged += ListViewOnItemsSelected;

            _disposables = new CompositeDisposable(4);
        }
        
        private void BindItem(VisualElement element, int index)
        {
            var logo = element.Q<Image>("message-type");
            var label = element.Q<Label>("message-text");
            var copy = element.Q<Button>("message-copy");

            // Debug.Log($"{index}");
            var entry = _entries[index];
            logo.style.backgroundImage = _loggerSettings.Textures[(int)entry.Type];
            logo.style.backgroundColor = _loggerSettings.Colors[(int)entry.Type];
            label.text = entry.GetLogText(_logger.Text);
            
            EventCallback<ClickEvent> clickHandler = _ =>
            {
                GUIUtility.systemCopyBuffer = label.text;
                BHLogger.Log<LogView>($"Copy log \"{label.text}\"");
            };
            
            copy.RegisterCallback(clickHandler);
            copy.userData = clickHandler;
        }
        private void UnbindItem(VisualElement element, int index)
        {
            var copy = element.Q<Button>("message-copy");

            if (copy.userData is EventCallback<ClickEvent> handler)
            {
                copy.UnregisterCallback(handler);
                copy.userData = null;
            }
        }
        private void ListViewOnItemsSelected(IEnumerable<object> selectedItems)
        {
            var entries = selectedItems.Select(item => (UserLogger.Entry)item);
            Debug.Log($"Selection={string.Join(" | ", entries.Select(entry => entry.Text))}");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _options.SubscribeCallback<ClickEvent>(OptionsClicked).AddTo(_disposables);
            _clear.SubscribeCallback<ClickEvent>(ClearClicked).AddTo(_disposables);
            _logger.OnLogged.Subscribe(OnLogged).AddTo(_disposables);
            Root.SubscribeCallback<FocusOutEvent>(OnFocusOut).AddTo(_disposables);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }
        protected override void HideImpl()
        {
            base.HideImpl();
            // CloseWindowOptions();
            _logList.ClearSelection();
        }

        private void OnLogged(UserLogger.Entry entry)
        {
            _entries.Insert(0, entry);
            _logList.RefreshItems();
            
            var newIndices = _logList.selectedIndices.Select(i => i + 1);
            _logList.SetSelectionWithoutNotify(newIndices);
        }
        private void OptionsClicked(ClickEvent evt)
        {
            
        }
        private void ClearClicked(ClickEvent evt)
        {
            // if (_logList.selectedIndex == -1)
            {
                _entries.Clear();
                _logList.RefreshItems();
            }
            // else
            {
                // foreach (var index in _logList.selectedIndices)
                    // _entries.RemoveAt(index);
            }
        }
        private void OnFocusOut(FocusOutEvent evt) => _logList.ClearSelection();
    }
}