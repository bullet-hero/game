using System;
using System.Runtime.InteropServices;
using BH.SDK.Models.Effects;
using BH.SDK.Rules;
using Unity.Mathematics;

namespace BH.Core.Models.States
{
    [Serializable]
    public struct EffectForcesState
    {
        public Vector3State orbitalVelocity; // 32 bytes
        public Vector3State orbitalCenterOffset; // 32 bytes
        
        public Vector2State startVelocityMin; // 24 bytes
        public Vector2State startVelocityMax; // 24 bytes
        public FloatState velocitySpeed; // 16 bytes
        
        public Vector2State linearVelocity; // 24 bytes
        public Vector2State linearForce; // 24 bytes
        public FloatState startGravityMin; // 16 bytes
        
        public FloatState startGravityMax; // 16 bytes
        public FloatState startAngularVelocityMin; // 16 bytes
        public FloatState startAngularVelocityMax; // 16 bytes

        public static EffectForcesState Default = new()
        {
            orbitalVelocity = new Vector3State(new float3(
                EffectRules.Forces.OrbitalVelocity_X_Default,
                EffectRules.Forces.OrbitalVelocity_Y_Default,
                EffectRules.Forces.OrbitalVelocity_Z_Default)),
            orbitalCenterOffset = new Vector3State(new float3(
                EffectRules.Forces.OrbitalCenterOffset_X_Default,
                EffectRules.Forces.OrbitalCenterOffset_Y_Default,
                EffectRules.Forces.OrbitalCenterOffset_Z_Default)),
            
            startVelocityMin = new Vector2State(new float2(
                EffectRules.Forces.StartVelocityMin_X_Default,
                EffectRules.Forces.StartVelocityMin_Y_Default)),
            startVelocityMax = new Vector2State(new float2(
                EffectRules.Forces.StartVelocityMax_X_Default,
                EffectRules.Forces.StartVelocityMax_Y_Default)),
            velocitySpeed = new FloatState(EffectRules.Forces.VelocitySpeed_Default),
            
            linearVelocity = new Vector2State(new float2(
                EffectRules.Forces.LinearVelocity_X_Default,
                EffectRules.Forces.LinearVelocity_Y_Default)),
            linearForce = new Vector2State(new float2(
                EffectRules.Forces.LinearForce_X_Default,
                EffectRules.Forces.LinearForce_Y_Default)),
            startGravityMin = new FloatState(EffectRules.Forces.StartGravityMin_Default),
            
            startGravityMax = new FloatState(EffectRules.Forces.StartGravityMax_Default),
            startAngularVelocityMin = new FloatState(EffectRules.Forces.StartAngularVelocityMin_Default),
            startAngularVelocityMax = new FloatState(EffectRules.Forces.StartAngularVelocityMax_Default),
        };
        
        public EffectForcesState(EffectObjectForces value)
        {
            startGravityMin = new FloatState(value.StartGravityMin);
            startGravityMax = new FloatState(value.StartGravityMax);
            startVelocityMin = new Vector2State(value.StartVelocityMin);
            startVelocityMax = new Vector2State(value.StartVelocityMax);
            startAngularVelocityMin = new FloatState(value.StartAngularVelocityMin);
            startAngularVelocityMax = new FloatState(value.StartAngularVelocityMax);
            linearVelocity = new Vector2State(value.LinearVelocity);
            orbitalVelocity = new Vector3State(value.OrbitalVelocity);
            orbitalCenterOffset = new Vector3State(value.OrbitalCenterOffset);
            velocitySpeed = new FloatState(value.VelocitySpeed);
            linearForce = new Vector2State(value.LinearForce);
        }
    }
}