using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.ViewsUnmanaged.Timelines.Drawers;
using Unity.Mathematics;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged.Timelines
{
    public class GlobalTimelineView : BaseTimelineView
    {
        private FrameTextDrawer _frameTextDrawer;
        
        public GlobalTimelineView(EditorSettings settings, VisualElement root) : base(root)
        {
            _frameTextDrawer = new FrameTextDrawer(settings.FrameText);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            SetSize(new float2(2500, 1800));
        }
    }
}