using System;
using BH.Core.Models.Instances;
using BH.Core.Models.Keyframes;
using BH.Shared.Collections;
using Unity.Collections;

namespace BH.Core.Models.Groups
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