namespace Core.Interfaces
{
    public interface IModelOperation
    {
        public void Execute();
        public void Undo();
    }
}