using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace BH.Shared.Collections
{
    /// <summary>
    ///     This is a dictionary guaranteed to have only one of each value and key.
    ///     It may be searched either by TFirst or by TSecond, giving a unique answer because it is 1 to 1.
    /// </summary>
    /// <typeparam name="TFirst">The type of the "key"</typeparam>
    /// <typeparam name="TSecond">The type of the "value"</typeparam>
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public class BiDictionary<TFirst, TSecond>
    {
        private readonly Dictionary<TFirst, TSecond> _firstToSecond;
        private readonly Dictionary<TSecond, TFirst> _secondToFirst;

        public IReadOnlyDictionary<TFirst, TSecond> FirstToSecond
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _firstToSecond;
        }
        public IReadOnlyDictionary<TSecond, TFirst> SecondToFirst
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _secondToFirst;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Dictionary<TFirst, TSecond> GetFirstToSecond() => _firstToSecond;
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Dictionary<TSecond, TFirst> GetSecondToFirst() => _secondToFirst;

        public int Count
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _firstToSecond.Count;
        }

        public BiDictionary()
        {
            _firstToSecond = new Dictionary<TFirst, TSecond>();
            _secondToFirst = new Dictionary<TSecond, TFirst>();
        }
        public BiDictionary(int capacity)
        {
            _firstToSecond = new Dictionary<TFirst, TSecond>(capacity);
            _secondToFirst = new Dictionary<TSecond, TFirst>(capacity);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Clear()
        {
            _firstToSecond.Clear();
            _secondToFirst.Clear();
        }
        
        public void Add(TFirst first, TSecond second)
        {
            if (_firstToSecond.ContainsKey(first) || _secondToFirst.ContainsKey(second))
                throw new ArgumentException("Duplicate first or second");

            _firstToSecond.Add(first, second);
            _secondToFirst.Add(second, first);
        }
        public TSecond GetByFirst(TFirst first)
        {
            return _firstToSecond.TryGetValue(first, out var second)
                ? second : throw new KeyNotFoundException(typeof(TFirst).Name);
        }
        public TFirst GetBySecond(TSecond second)
        {
            return _secondToFirst.TryGetValue(second, out var first)
                ? first : throw new KeyNotFoundException(typeof(TSecond).Name);
        }
        public void RemoveByFirst(TFirst first)
        {
            if (!_firstToSecond.Remove(first, out var second))
                throw new ArgumentException("first");

            _secondToFirst.Remove(second);
        }
        public void RemoveBySecond(TSecond second)
        {
            if (!_secondToFirst.Remove(second, out var first))
                throw new ArgumentException("second");

            _firstToSecond.Remove(first);
        }
        
        public bool TryAdd(TFirst first, TSecond second)
        {
            if (_firstToSecond.ContainsKey(first) || _secondToFirst.ContainsKey(second))
                return false;

            _firstToSecond.Add(first, second);
            _secondToFirst.Add(second, first);
            return true;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryGetByFirst(TFirst first, out TSecond second) => _firstToSecond.TryGetValue(first, out second);
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryGetBySecond(TSecond second, out TFirst first) => _secondToFirst.TryGetValue(second, out first);

        public bool TryRemoveByFirst(TFirst first)
        {
            if (!_firstToSecond.Remove(first, out var second))
                return false;
            
            _secondToFirst.Remove(second);
            return true;
        }
        public bool TryRemoveBySecond(TSecond second)
        {
            if (!_secondToFirst.Remove(second, out var first))
                return false;
            
            _firstToSecond.Remove(first);
            return true;
        }
    }
}