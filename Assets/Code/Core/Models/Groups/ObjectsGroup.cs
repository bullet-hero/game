using System;
using BH.Shared.Collections;
using Core.Models.Keyframes;
using Core.Models.Objects;
using Unity.Collections;

namespace Core.Models.Groups
{
    public struct ObjectsGroup : IDisposable
    {
        public NativeHashMap<int, InstanceState> Instances;
        public NativeListedHashMap<int, PosState> PosStates;
        public NativeListedHashMap<int, RotState> RotStates;
        public NativeListedHashMap<int, ScaState> ScaStates;

        public void Dispose()
        {
            Instances.Dispose();
            PosStates.Dispose();
            RotStates.Dispose();
            ScaStates.Dispose();
        }
    }
}