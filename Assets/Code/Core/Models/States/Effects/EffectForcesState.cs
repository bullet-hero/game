using System;
using System.Runtime.InteropServices;
using BH.SDK.Models.Effects;
using BH.SDK.Rules;
using Unity.Mathematics;
using UnityEngine.Serialization;

namespace BH.Core.Models.States
{
    [Serializable]
    public struct EffectForcesState
    {
        [FormerlySerializedAs("OrbitalVelocity")]
        public Vector3State orbitalVelocity;
        [FormerlySerializedAs("OrbitalCenterOffset")]
        public Vector3State orbitalCenterOffset;
        
        [FormerlySerializedAs("StartVelocityMin")]
        public Vector2State startVelocityMin;
        [FormerlySerializedAs("StartVelocityMax")]
        public Vector2State startVelocityMax;
        [FormerlySerializedAs("VelocitySpeed")]
        public FloatState velocitySpeed;
        
        [FormerlySerializedAs("LinearVelocity")]
        public Vector2State linearVelocity;
        [FormerlySerializedAs("LinearForce")]
        public Vector2State linearForce;
        [FormerlySerializedAs("StartGravityMin")]
        public FloatState startGravityMin;
        
        [FormerlySerializedAs("StartGravityMax")]
        public FloatState startGravityMax;
        [FormerlySerializedAs("StartAngularVelocityMin")]
        public FloatState startAngularVelocityMin;
        [FormerlySerializedAs("StartAngularVelocityMax")]
        public FloatState startAngularVelocityMax;

        public static readonly EffectForcesState Default = new()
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
        
        // A NULL FORCE IS ONE THE AUTHOR NEVER SET, and it reads back as the neutral. Starting from
        // Default and overwriting what is present is what keeps that promise without restating a
        // single default here - the one above is the only place they are written down.
        public EffectForcesState(EffectObjectForces value)
        {
            this = Default;
            if (value is null) return;

            if (value.StartGravityMin != null) startGravityMin = new FloatState(value.StartGravityMin);
            if (value.StartGravityMax != null) startGravityMax = new FloatState(value.StartGravityMax);
            if (value.StartVelocityMin != null) startVelocityMin = new Vector2State(value.StartVelocityMin);
            if (value.StartVelocityMax != null) startVelocityMax = new Vector2State(value.StartVelocityMax);
            if (value.StartAngularVelocityMin != null)
                startAngularVelocityMin = new FloatState(value.StartAngularVelocityMin);
            if (value.StartAngularVelocityMax != null)
                startAngularVelocityMax = new FloatState(value.StartAngularVelocityMax);
            if (value.LinearVelocity != null) linearVelocity = new Vector2State(value.LinearVelocity);
            if (value.OrbitalVelocity != null) orbitalVelocity = new Vector3State(value.OrbitalVelocity);
            if (value.OrbitalCenterOffset != null)
                orbitalCenterOffset = new Vector3State(value.OrbitalCenterOffset);
            if (value.VelocitySpeed != null) velocitySpeed = new FloatState(value.VelocitySpeed);
            if (value.LinearForce != null) linearForce = new Vector2State(value.LinearForce);
        }
    }
}