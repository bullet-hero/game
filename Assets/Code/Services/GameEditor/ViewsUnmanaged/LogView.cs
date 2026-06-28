using BH.Services.Root.Services;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    public class LogView : View
    {
        private readonly UserLogger _logger;
        
        // TODO finish ListView, update more clearly 

        private readonly CompositeDisposable _disposables;
        
        public LogView(UserLogger logger, VisualElement root) : base(root)
        {
            _logger = logger;

            _disposables = new CompositeDisposable(4);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }
    }
}