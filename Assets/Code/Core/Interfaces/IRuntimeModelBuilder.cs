namespace Core.Interfaces
{
    public interface IRuntimeModelBuilder<in TJsonModel>
    {
        public void BuildFull(TJsonModel model);
        public void BuildPartial(TJsonModel model);
    }
}