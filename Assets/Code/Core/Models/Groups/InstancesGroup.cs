using System;
using BH.Shared.Collections;
using Core.Models.Instances;
using Core.Models.Keyframes;
using Unity.Collections;

namespace Core.Models.Groups
{
    public struct InstancesGroup : IDisposable
    {
        public NativeHashMap<int, Instance> Instances;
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