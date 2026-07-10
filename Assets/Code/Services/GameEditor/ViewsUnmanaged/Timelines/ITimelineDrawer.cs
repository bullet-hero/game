namespace BH.Services.GameEditor.ViewsUnmanaged.Timelines
{
    public interface ITimelineDrawer
    {
        public void Create(BaseTimelineView view);
        public void Update(BaseTimelineView view);
        public void Destroy(BaseTimelineView view);
    }
}