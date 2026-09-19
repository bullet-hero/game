using System;
using BH.Core.Models.Interfaces;
using BH.SDK.Models.Enums.Values;

namespace BH.Core.Extensions
{
    public static class StateValuesEquatable
    {
        public static bool EqualsFloat<T>(ref T self, ref T other) where T : unmanaged, IFloatState
        {
            var selfType = self.GetStateType();
            if (selfType != other.GetStateType()) return false;

            return selfType switch
            {
                FloatType.Value => self.GetValue().Equals(other.GetValue()),
                FloatType.RandomMinMax => self.GetValue().Equals(other.GetValue())
                                          && self.GetValue2().Equals(other.GetValue2()),
                FloatType.RandomMinMaxStep => self.GetValue().Equals(other.GetValue())
                                              && self.GetValue2().Equals(other.GetValue2())
                                              && self.GetAdditional().Equals(other.GetAdditional()),
                _ => throw new ArgumentOutOfRangeException()
            };
        }

        public static int GetHashCodeFloat<T>(ref T self) where T : unmanaged, IFloatState
        {
            var selfType = self.GetStateType();
            return selfType switch
            {
                FloatType.Value => HashCode.Combine(selfType, self.GetValue()),
                FloatType.RandomMinMax => HashCode.Combine(selfType, self.GetValue(), self.GetValue2()),
                FloatType.RandomMinMaxStep => HashCode.Combine(selfType, self.GetValue(), self.GetValue2(), self.GetAdditional()),
                _ => throw new ArgumentOutOfRangeException()
            };
        }
        
        public static bool EqualsInt<T>(ref T self, ref T other) where T : unmanaged, IIntState
        {
            var selfType = self.GetStateType();
            if (selfType != other.GetStateType()) return false;

            return selfType switch
            {
                IntType.Value => self.GetValue().Equals(other.GetValue()),
                IntType.RandomMinMax => self.GetValue().Equals(other.GetValue())
                                        && self.GetValue2().Equals(other.GetValue2()),
                IntType.RandomMinMaxStep => self.GetValue().Equals(other.GetValue())
                                            && self.GetValue2().Equals(other.GetValue2())
                                            && self.GetAdditional().Equals(other.GetAdditional()),
                _ => throw new ArgumentOutOfRangeException()
            };
        }

        public static int GetHashCodeInt<T>(ref T self) where T : unmanaged, IIntState
        {
            var selfType = self.GetStateType();
            return selfType switch
            {
                IntType.Value => HashCode.Combine(selfType, self.GetValue()),
                IntType.RandomMinMax => HashCode.Combine(selfType, self.GetValue(), self.GetValue2()),
                IntType.RandomMinMaxStep => HashCode.Combine(selfType, self.GetValue(), self.GetValue2(), self.GetAdditional()),
                _ => throw new ArgumentOutOfRangeException()
            };
        }
        
        // A UNIFORM VARIANT SHARES ITS SIBLING'S ARM, and may, because every Equals below
        // compares selfType for equality BEFORE the switch runs - so an or-arm can never
        // conflate two variants, only spare them a duplicated body. They read the same
        // slots by construction: uniform is a difference in how the value RESOLVES, not in
        // what is stored.

        public static bool EqualsVector2<T>(ref T self, ref T other) where T : unmanaged, IVector2State
        {
            var selfType = self.GetStateType();
            if (selfType != other.GetStateType()) return false;

            return selfType switch
            {
                VectorType.Value => self.GetValue().Equals(other.GetValue()),
                VectorType.RandomRect or VectorType.RandomRectUniform => self.GetValue().Equals(other.GetValue())
                                         && self.GetValue2().Equals(other.GetValue2()),
                VectorType.RandomRectStep or VectorType.RandomRectStepUniform => self.GetValue().Equals(other.GetValue())
                                             && self.GetValue2().Equals(other.GetValue2())
                                             && self.GetAdditional().Equals(other.GetAdditional()),
                VectorType.RandomCircle => self.GetValue().Equals(other.GetValue())
                                           && self.GetAdditional().Equals(other.GetAdditional()),
                _ => throw new ArgumentOutOfRangeException()
            };
        }

        public static int GetHashCodeVector2<T>(ref T self) where T : unmanaged, IVector2State
        {
            var selfType = self.GetStateType();
            return selfType switch
            {
                VectorType.Value => HashCode.Combine(selfType, self.GetValue()),
                VectorType.RandomRect or VectorType.RandomRectUniform => HashCode.Combine(selfType, self.GetValue(), self.GetValue2()),
                VectorType.RandomRectStep or VectorType.RandomRectStepUniform => HashCode.Combine(selfType, self.GetValue(), self.GetValue2(), self.GetAdditional()),
                VectorType.RandomCircle => HashCode.Combine(selfType, self.GetValue(), self.GetAdditional()),
                _ => throw new ArgumentOutOfRangeException()
            };
        }
        
        public static bool EqualsVector3<T>(ref T self, ref T other) where T : unmanaged, IVector3State
        {
            var selfType = self.GetStateType();
            if (selfType != other.GetStateType()) return false;

            return selfType switch
            {
                VectorType.Value => self.GetValue().Equals(other.GetValue()),
                VectorType.RandomRect or VectorType.RandomRectUniform => self.GetValue().Equals(other.GetValue())
                                         && self.GetValue2().Equals(other.GetValue2()),
                VectorType.RandomRectStep or VectorType.RandomRectStepUniform => self.GetValue().Equals(other.GetValue())
                                             && self.GetValue2().Equals(other.GetValue2())
                                             && self.GetAdditional().Equals(other.GetAdditional()),
                VectorType.RandomCircle => self.GetValue().Equals(other.GetValue())
                                           && self.GetAdditional().Equals(other.GetAdditional()),
                _ => throw new ArgumentOutOfRangeException()
            };
        }

        public static int GetHashCodeVector3<T>(ref T self) where T : unmanaged, IVector3State
        {
            var selfType = self.GetStateType();
            return selfType switch
            {
                VectorType.Value => HashCode.Combine(selfType, self.GetValue()),
                VectorType.RandomRect or VectorType.RandomRectUniform => HashCode.Combine(selfType, self.GetValue(), self.GetValue2()),
                VectorType.RandomRectStep or VectorType.RandomRectStepUniform => HashCode.Combine(selfType, self.GetValue(), self.GetValue2(), self.GetAdditional()),
                VectorType.RandomCircle => HashCode.Combine(selfType, self.GetValue(), self.GetAdditional()),
                _ => throw new ArgumentOutOfRangeException()
            };
        }
        
        public static bool EqualsVector4<T>(ref T self, ref T other) where T : unmanaged, IVector4State
        {
            var selfType = self.GetStateType();
            if (selfType != other.GetStateType()) return false;

            return selfType switch
            {
                VectorType.Value => self.GetValue().Equals(other.GetValue()),
                VectorType.RandomRect or VectorType.RandomRectUniform => self.GetValue().Equals(other.GetValue())
                                         && self.GetValue2().Equals(other.GetValue2()),
                VectorType.RandomRectStep or VectorType.RandomRectStepUniform => self.GetValue().Equals(other.GetValue())
                                             && self.GetValue2().Equals(other.GetValue2())
                                             && self.GetAdditional().Equals(other.GetAdditional()),
                VectorType.RandomCircle => self.GetValue().Equals(other.GetValue())
                                           && self.GetAdditional().Equals(other.GetAdditional()),
                _ => throw new ArgumentOutOfRangeException()
            };
        }

        public static int GetHashCodeVector4<T>(ref T self) where T : unmanaged, IVector4State
        {
            var selfType = self.GetStateType();
            return selfType switch
            {
                VectorType.Value => HashCode.Combine(selfType, self.GetValue()),
                VectorType.RandomRect or VectorType.RandomRectUniform => HashCode.Combine(selfType, self.GetValue(), self.GetValue2()),
                VectorType.RandomRectStep or VectorType.RandomRectStepUniform => HashCode.Combine(selfType, self.GetValue(), self.GetValue2(), self.GetAdditional()),
                VectorType.RandomCircle => HashCode.Combine(selfType, self.GetValue(), self.GetAdditional()),
                _ => throw new ArgumentOutOfRangeException()
            };
        }
        
        public static bool EqualsColor4<T>(ref T self, ref T other) where T : unmanaged, IColor4State
        {
            var selfType = self.GetStateType();
            if (selfType != other.GetStateType()) return false;

            return selfType switch
            {
                ColorType.Value => self.GetValue().Equals(other.GetValue()),
                ColorType.ThemeRef => self.GetAdditional().Equals(other.GetAdditional()),
                ColorType.RandomMinMax or ColorType.RandomMinMaxUniform => self.GetValue().Equals(other.GetValue()) &&
                                          self.GetValue2().Equals(other.GetValue2()),
                _ => throw new ArgumentOutOfRangeException()
            };
        }

        public static int GetHashCodeColor4<T>(ref T self) where T : unmanaged, IColor4State
        {
            var selfType = self.GetStateType();
            return selfType switch
            {
                ColorType.Value => HashCode.Combine(selfType, self.GetValue()),
                ColorType.ThemeRef => HashCode.Combine(selfType, self.GetAdditional()),
                ColorType.RandomMinMax or ColorType.RandomMinMaxUniform => HashCode.Combine(selfType, self.GetValue(), self.GetValue2()),
                _ => throw new ArgumentOutOfRangeException()
            };
        }
        
        public static bool EqualsColor3<T>(ref T self, ref T other) where T : unmanaged, IColor3State
        {
            var selfType = self.GetStateType();
            if (selfType != other.GetStateType()) return false;

            return selfType switch
            {
                ColorType.Value => self.GetValue().Equals(other.GetValue()),
                ColorType.ThemeRef => self.GetAdditional().Equals(other.GetAdditional()),
                ColorType.RandomMinMax or ColorType.RandomMinMaxUniform => self.GetValue().Equals(other.GetValue()) &&
                                          self.GetValue2().Equals(other.GetValue2()),
                _ => throw new ArgumentOutOfRangeException()
            };
        }

        public static int GetHashCodeColor3<T>(ref T self) where T : unmanaged, IColor3State
        {
            var selfType = self.GetStateType();
            return selfType switch
            {
                ColorType.Value => HashCode.Combine(selfType, self.GetValue()),
                ColorType.ThemeRef => HashCode.Combine(selfType, self.GetAdditional()),
                ColorType.RandomMinMax or ColorType.RandomMinMaxUniform => HashCode.Combine(selfType, self.GetValue(), self.GetValue2()),
                _ => throw new ArgumentOutOfRangeException()
            };
        }

        public static bool EqualsColor4X4<T>(ref T self, ref T other) where T : unmanaged, IColor4X4State
        {
            var selfType1 = self.GetStateTypeBL();
            if (selfType1 != other.GetStateTypeBL()) return false;
            
            var selfType2 = self.GetStateTypeBR();
            if (selfType2 != other.GetStateTypeBR()) return false;
            
            var selfType3 = self.GetStateTypeTL();
            if (selfType3 != other.GetStateTypeTL()) return false;
            
            var selfType4 = self.GetStateTypeTR();
            if (selfType4 != other.GetStateTypeTR()) return false;

            var equals1 = selfType1 switch
            {
                ColorType.Value => self.GetValueBL1().Equals(other.GetValueBL1()),
                ColorType.ThemeRef => self.GetAdditionalBL().Equals(other.GetAdditionalBL()),
                ColorType.RandomMinMax or ColorType.RandomMinMaxUniform => self.GetValueBL1().Equals(other.GetValueBL1())
                                          && self.GetValueBL2().Equals(other.GetValueBL2()),
                _ => throw new ArgumentOutOfRangeException()
            };
            if (!equals1) return false;

            var equals2 = selfType2 switch
            {
                ColorType.Value => self.GetValueBR1().Equals(other.GetValueBR1()),
                ColorType.ThemeRef => self.GetAdditionalBR().Equals(other.GetAdditionalBR()),
                ColorType.RandomMinMax or ColorType.RandomMinMaxUniform => self.GetValueBR1().Equals(other.GetValueBR1())
                                          && self.GetValueBR2().Equals(other.GetValueBR2()),
                _ => throw new ArgumentOutOfRangeException()
            };
            if (!equals2) return false;

            var equals3 = selfType3 switch
            {
                ColorType.Value => self.GetValueTL1().Equals(other.GetValueTL1()),
                ColorType.ThemeRef => self.GetAdditionalTL().Equals(other.GetAdditionalTL()),
                ColorType.RandomMinMax or ColorType.RandomMinMaxUniform => self.GetValueTL1().Equals(other.GetValueTL1())
                                          && self.GetValueTL2().Equals(other.GetValueTL2()),
                _ => throw new ArgumentOutOfRangeException()
            };
            if (!equals3) return false;

            var equals4 = selfType4 switch
            {
                ColorType.Value => self.GetValueTR1().Equals(other.GetValueTR1()),
                ColorType.ThemeRef => self.GetAdditionalTR().Equals(other.GetAdditionalTR()),
                ColorType.RandomMinMax or ColorType.RandomMinMaxUniform => self.GetValueTR1().Equals(other.GetValueTR1())
                                          && self.GetValueTR2().Equals(other.GetValueTR2()),
                _ => throw new ArgumentOutOfRangeException()
            };
            return equals4;
        }

        public static int GetHashCodeColor4X4<T>(ref T self) where T : unmanaged, IColor4X4State
        {
            var selfType1 = self.GetStateTypeBL();
            var selfType2 = self.GetStateTypeBR();
            var selfType3 = self.GetStateTypeTL();
            var selfType4 = self.GetStateTypeTR();
            
            var hashCode1 = selfType1 switch
            {
                ColorType.Value => HashCode.Combine(selfType1, self.GetValueBL1()),
                ColorType.ThemeRef => HashCode.Combine(selfType1, self.GetAdditionalBL()),
                ColorType.RandomMinMax or ColorType.RandomMinMaxUniform => HashCode.Combine(selfType1, self.GetValueBL1(), self.GetValueBL2()),
                _ => throw new ArgumentOutOfRangeException()
            };
            var hashCode2 = selfType2 switch
            {
                ColorType.Value => HashCode.Combine(selfType2, self.GetValueBR1()),
                ColorType.ThemeRef => HashCode.Combine(selfType2, self.GetAdditionalBR()),
                ColorType.RandomMinMax or ColorType.RandomMinMaxUniform => HashCode.Combine(selfType2, self.GetValueBR1(), self.GetValueBR2()),
                _ => throw new ArgumentOutOfRangeException()
            };
            var hashCode3 = selfType3 switch
            {
                ColorType.Value => HashCode.Combine(selfType3, self.GetValueTL1()),
                ColorType.ThemeRef => HashCode.Combine(selfType3, self.GetAdditionalTL()),
                ColorType.RandomMinMax or ColorType.RandomMinMaxUniform => HashCode.Combine(selfType3, self.GetValueTL1(), self.GetValueTL2()),
                _ => throw new ArgumentOutOfRangeException()
            };
            var hashCode4 = selfType4 switch
            {
                ColorType.Value => HashCode.Combine(selfType4, self.GetValueTR1()),
                ColorType.ThemeRef => HashCode.Combine(selfType4, self.GetAdditionalTR()),
                ColorType.RandomMinMax or ColorType.RandomMinMaxUniform => HashCode.Combine(selfType4, self.GetValueTR1(), self.GetValueTR2()),
                _ => throw new ArgumentOutOfRangeException()
            };
            return HashCode.Combine(hashCode1, hashCode2, hashCode3, hashCode4);
        }
    }
}