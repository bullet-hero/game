using SimpleUITK;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace Services.Menu.Views
{
    public class PlaylistsView : View, ITickable
    {
        private readonly LoadingImageView _loadingImageView;
        
        public PlaylistsView(VisualElement root) : base(root)
        {
            _loadingImageView = new LoadingImageView(root.Q("loading-image"));
        }

        public void Tick()
        {
            _loadingImageView.Tick();
        }
    }
}