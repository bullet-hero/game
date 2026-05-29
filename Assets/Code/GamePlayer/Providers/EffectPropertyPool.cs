using System;
using System.Collections.Generic;

namespace BH.GamePlayer.Providers
{
    public class EffectPropertyPool<T>
    {
        private readonly Func<T> _onCreate;
        private readonly Stack<T> _pool;
        private readonly Dictionary<(int, int), T> _active;

        public EffectPropertyPool(Func<T> onCreate, int initialCapacity = 16)
        {
            _onCreate = onCreate;
            _pool = new Stack<T>(initialCapacity);
            _active = new Dictionary<(int, int), T>(initialCapacity);

            for (var i = 0; i < initialCapacity; i++)
                _pool.Push(_onCreate());
        }

        public T Get(int effectIndex, int propertyIndex)
        {
            var value = _pool.Count > 0 ? _pool.Pop() : _onCreate();
            
            _active[(effectIndex, propertyIndex)] = value;
            return value;
        }
        public void Return(int effectIndex, int propertyIndex)
        {
            var value = _active[(effectIndex, propertyIndex)];
            _pool.Push(value);
        }
    }
}