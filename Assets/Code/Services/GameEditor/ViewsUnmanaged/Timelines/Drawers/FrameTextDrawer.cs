using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged.Timelines.Drawers
{
    public class FrameTextDrawer : ITimelineDrawer
    {
        private readonly VisualTreeAsset _asset;

        public FrameTextDrawer(VisualTreeAsset asset)
        {
            _asset = asset;
        }

        public void Create(BaseTimelineView view)
        {
            throw new System.NotImplementedException();
        }
        public void Update(BaseTimelineView view)
        {
            throw new System.NotImplementedException();
        }
        public void Destroy(BaseTimelineView view)
        {
            throw new System.NotImplementedException();
        }
    }
}