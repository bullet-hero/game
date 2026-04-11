using System;
using BH.Shared.Collections;
using Core.Models.Keyframes;
using Core.Models.Objects;
using Unity.Collections;

namespace Core.Models.Data
{
    public struct ObjectsData : IDisposable
    {
        public NativeHashMap<int, ObjectInstance> Objects;
        public NativeListedHashMap<int, PosInstance> PosInstance;
        public NativeListedHashMap<int, RotInstance> RotInstance;
        public NativeListedHashMap<int, ScaInstance> ScaInstance;

        public void Dispose()
        {
            Objects.Dispose();
            PosInstance.Dispose();
            RotInstance.Dispose();
            ScaInstance.Dispose();
        }
    }
}