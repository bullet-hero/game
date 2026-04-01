namespace BH.Player.Instances
{
    public struct InstanceHandle
    {
        public int Id;
        public int Generation;

        public string TempObject;
        // TODO instance ref struct

        public bool IsValid() => TempObject != null;
    }
}