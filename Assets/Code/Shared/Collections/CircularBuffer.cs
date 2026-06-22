using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace BH.Shared.Collections
{
    public class CircularBuffer<T> : IEnumerable<T>
    {
        private readonly T[] _buffer;
        private readonly int _capacity;

        private int _head; // index for writing
        private int _tail; // index for reading
        private int _count;
    
        public CircularBuffer(int capacity)
        {
            Debug.Assert(capacity > 0, "Capacity must be positive");
        
            _capacity = capacity;
            _buffer = new T[capacity];
            _head = 0;
            _tail = 0;
            _count = 0;
        }
    
        public int Count => _count;
        public int Capacity => _capacity;
        
        public bool IsEmpty => _count == 0;
        public bool IsFull => _count == _capacity;
        public int FreeSpace => _capacity - _count;
    
        public void Enqueue(T item)
        {
            Debug.Assert(item != null, "item can't be null");
        
            _buffer[_head] = item;
            _head = (_head + 1) % _capacity;
        
            if (_count == _capacity)
            {
                // overflow - rewrite most oldest element
                _tail = (_tail + 1) % _capacity;
            }
            else
            {
                _count++;
            }
        }
    
        public bool TryEnqueue(T item, bool overwriteIfFull = false)
        {
            Debug.Assert(item != null, "item can't be null");
        
            if (_count == _capacity && !overwriteIfFull)
                return false;
        
            Enqueue(item);
            return true;
        }
    
        public T Dequeue()
        {
            Debug.Assert(!IsEmpty, "Buffer is empty");
        
            var item = _buffer[_tail];
            _buffer[_tail] = default;
            _tail = (_tail + 1) % _capacity;
            _count--;
        
            return item;
        }
    
        public bool TryDequeue(out T item)
        {
            if (IsEmpty)
            {
                item = default;
                return false;
            }
        
            item = Dequeue();
            return true;
        }
    
        public T Peek()
        {
            Debug.Assert(!IsEmpty, "Buffer is empty");
        
            return _buffer[_tail];
        }
        
        public T this[int index]
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get
            {
                Debug.Assert(index >= 0 && index < _count, $"Index {index} out of range (0..{_count - 1})");
            
                var actualIndex = (_tail + index) % _capacity;
                return _buffer[actualIndex];
            }
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            set
            {
                Debug.Assert(index >= 0 && index < _count, $"Index {index} out of range (0..{_count - 1})");
                Debug.Assert(value != null, "Value can't be null");
            
                var actualIndex = (_tail + index) % _capacity;
                _buffer[actualIndex] = value;
            }
        }
    
        public void Clear()
        {
            Array.Clear(_buffer, 0, _capacity);
            _head = 0;
            _tail = 0;
            _count = 0;
        }
    
        public bool Contains(T item)
        {
            if (item == null) return false;
        
            for (var i = 0; i < _count; i++)
            {
                if (Equals(_buffer[(_tail + i) % _capacity], item))
                    return true;
            }
            return false;
        }
    
        public T[] ToArray()
        {
            var array = new T[_count];
            for (var i = 0; i < _count; i++)
            {
                array[i] = _buffer[(_tail + i) % _capacity];
            }
            return array;
        }

        public Enumerator GetEnumerator() => new(this);
        IEnumerator<T> IEnumerable<T>.GetEnumerator() => new Enumerator(this);
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        public struct Enumerator : IEnumerator<T>
        {
            private readonly CircularBuffer<T> _buffer;
            private int _index;

            public Enumerator(CircularBuffer<T> buffer)
            {
                _buffer = buffer;
                _index = _buffer._tail - 1;
            }

            public bool MoveNext()
            {
                ++_index;
                return _index < _buffer._capacity;
            }
            public void Reset()
            {
                _index = -1;
            }
            public void Dispose()
            {
                Reset();
            }

            public T Current => _buffer[_index];
            public int CurrentIndex => _index;
            object IEnumerator.Current => Current;
        }
    }
}