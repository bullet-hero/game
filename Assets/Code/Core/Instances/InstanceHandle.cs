namespace Core.Instances
{
    public struct InstanceHandle
    {
        public int Id;
        public int Generation;

        public string TempObject;
        // TODO instance ref struct or delete

        public bool IsValid() => TempObject != null;
    }
}