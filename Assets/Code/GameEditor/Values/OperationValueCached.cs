namespace BH.GameEditor.Values
{
    public struct OperationValueCached<TObject>
    {
        private TObject _value;
        
        public TObject Get() => _value;
        public bool Initialized { get; private set; }
        
        public void Set(TObject value)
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