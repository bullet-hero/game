using BH.Services.GameEditor.Services;
using BH.Services.Root.Services;
using BH.Services.Shared;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    public class InspectorView : View
    {
        private readonly GameData _gameData;
        private readonly SelectionService _selection;
        private readonly CompositeDisposable _disposables;
        
        public InspectorView(GameData gameData, SelectionService selection, VisualElement root) : base(root)
        {
            _gameData = gameData;
            _selection = selection;
            _disposables = new CompositeDisposable(4);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _selection.OnAdd.Subscribe(OnAdd).AddTo(_disposables);
            _selection.OnRemove.Subscribe(OnRemove).AddTo(_disposables);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }

        private void OnAdd(int objectId)
        {
            var objectType = _gameData.LevelState.Instances.ObjectTypes[objectId];
            
        }
        private void OnRemove(int objectId)
        {
            
        }
    }
}