using System.Runtime.InteropServices;
using BHSDK.Models.Effects;

namespace Core.Models.Values
{
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct EffectInstanceForcesState
    {
        // size = 240 bytes, elements size = 240 bytes, padding = 0 bytes
        public const int ByteSize = Vector3State.ByteSize * 2 + Vector2State.ByteSize * 4 + FloatState.ByteSize * 5;
        
        public Vector3State OrbitalVelocity; // 32 bytes
        public Vector3State OrbitalCenterOffset; // 32 bytes
        public Vector2State StartVelocityMin; // 24 bytes
        public Vector2State StartVelocityMax; // 24 bytes
        public Vector2State LinearVelocity; // 24 bytes
        public Vector2State LinearForce; // 24 bytes
        public FloatState StartGravityModifierMin; // 16 bytes
        public FloatState StartGravityModifierMax; // 16 bytes
        public FloatState StartAngularVelocityMin; // 16 bytes
        public FloatState StartAngularVelocityMax; // 16 bytes
        public FloatState VelocitySpeedModifier; // 16 bytes
        
        public EffectInstanceForcesState(EffectObjectForces value)
        {
            StartGravityModifierMin = new FloatState(value.StartGravityMin);
            StartGravityModifierMax = new FloatState(value.StartGravityMax);
            StartVelocityMin = new Vector2State(value.StartVelocityMin);
            StartVelocityMax = new Vector2State(value.StartVelocityMax);
            StartAngularVelocityMin = new FloatState(value.StartAngularVelocityMin);
            StartAngularVelocityMax = new FloatState(value.StartAngularVelocityMax);
            LinearVelocity = new Vector2State(value.LinearVelocity);
            OrbitalVelocity = new Vector3State(value.OrbitalVelocity);
            OrbitalCenterOffset = new Vector3State(value.OrbitalCenterOffset);
            VelocitySpeedModifier = new FloatState(value.VelocitySpeed);
            LinearForce = new Vector2State(value.LinearForce);
        }
    }
}