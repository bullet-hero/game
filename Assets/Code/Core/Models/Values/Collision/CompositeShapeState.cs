using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Core.Models.Values.Collision
{
    [StructLayout(LayoutKind.Explicit, Size = ByteSize, Pack = BytePack)]
    public unsafe struct CompositeShapeState
    {
        [FieldOffset(0)] private byte _length;
        [FieldOffset(4)] private ShapeState _shape0;
        [FieldOffset(36)] private ShapeState _shape1;
        [FieldOffset(68)] private ShapeState _shape2;
        [FieldOffset(100)] private ShapeState _shape3;
        
        public const int ByteSize = 128;
        public const int BytePack = 64;
        public const int MaxLength = 4;

        private const int KeyOffset = 4;
        private const int KeyStride = 32;
        
        public byte Length
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _length;
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            set
            {
                Debug.Assert(value < MaxLength, "Length out of range");
                _length = value;
            }
        }
        public ShapeState this[int index]
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Get(index);
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            set => Set(index, value);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ShapeState Get(int index)
        {
            Debug.Assert(index >= 0 && index < Length, "Index out of range");
            
            fixed (CompositeShapeState* pThis = &this)
            {
                var pBytes = (byte*)pThis;
                var pKey = (ShapeState*)(pBytes + KeyOffset + index * KeyStride);
                return *pKey;
            }
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Set(int index, ShapeState value)
        {
            Debug.Assert(index >= 0 && index < Length, "Index out of range");
            
            fixed (CompositeShapeState* pThis = &this)
            {
                var pBytes = (byte*)pThis;
                var pKey = (ShapeState*)(pBytes + KeyOffset + index * KeyStride);
                *pKey = value;
            }
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ref ShapeState GetRef(int index)
        {
            Debug.Assert(index >= 0 && index < Length, "Index out of range");
            
            fixed (CompositeShapeState* pThis = &this)
            {
                var pBytes = (byte*)pThis;
                var pKey = (ShapeState*)(pBytes + KeyOffset + index * KeyStride);
                return ref *pKey;
            }
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Clear() => this = default;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Any() => Length > 0;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool All() => Length == MaxLength;
        
        public static readonly CompositeShapeState Default = new();
        
        
    }
}