namespace BH.Core.Interfaces
{
    public interface IModelOperation<in TModel>
    {
        public void Redo(TModel model);
        public void Undo(TModel model);
    }
}