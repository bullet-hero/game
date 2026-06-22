using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    public class LevelMetadataView : View
    {
        private readonly TextField _levelNameField;
        private readonly TextField _levelDescriptionField;
        
        private readonly CompositeDisposable _disposables;
        
        public LevelMetadataView(VisualElement root) : base(root)
        {
            _levelNameField = root.Q<TextField>("parameters-level-name");
            _levelDescriptionField = root.Q<TextField>("parameters-level-description");
            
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