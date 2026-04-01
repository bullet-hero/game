namespace BH.GameEditor.Operations.Values
{
    public struct ObjectOperationValue<TObject>
    {
        private TObject _value;
        
        public TObject Get() => _value;
        public bool Initialized { get; private set; }
        
        public void Init(TObject value)
        {
            _value = value;
            Initialized = true;
        }
        public void Reset()
        {
            _value = default;
            Initialized = false;
        }
    }
}