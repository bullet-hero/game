using System.Collections.Generic;

namespace BH.Core.Services.Pools
{
    public abstract class BaseIdPool<TId> where TId : unmanaged
    {
        private readonly HashSet<TId> _used;
        private readonly Queue<TId> _free;

        protected BaseIdPool(int capacity)
        {
            _used = new HashSet<TId>(capacity);
            _free = new Queue<TId>(capacity);
        }

        public TId Get()
        {
            if (_free.Count > 0)
            {
                var id = _free.Dequeue();
                _used.Add(id);
                return id;
            }
            {
                var id = CreateNew();
                _used.Add(id);
                return id;
            }
        }
        public void Return(TId id)
        {
            if (_used.Remove(id))
            {
                _free.Enqueue(id);
            }
        }

        protected abstract TId CreateNew();
    }
}