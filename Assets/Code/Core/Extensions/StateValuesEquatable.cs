using System;
using BH.Core.Models.Interfaces;
using BH.SDK.Models.Enum.Values;

namespace BH.Core.Extensions
{
    public static class StateValuesEquatable
    {
        public static bool EqualsFloat<T>(ref T self, ref T other) where T : unmanaged, IFloatState
        {
            var selfType = self.GetType();
            if (selfType != other.GetType()) return false;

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
            var selfType = self.GetType();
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
            var selfType = self.GetType();
            if (selfType != other.GetType()) return false;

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
            var selfType = self.GetType();
            return selfType switch
            {
                IntType.Value => HashCode.Combine(selfType, self.GetValue()),
                IntType.RandomMinMax => HashCode.Combine(selfType, self.GetValue(), self.GetValue2()),
                IntType.RandomMinMaxStep => HashCode.Combine(selfType, self.GetValue(), self.GetValue2(), self.GetAdditional()),
                _ => throw new ArgumentOutOfRangeException()
            };
        }
        
        public static bool EqualsVector2<T>(ref T self, ref T other) where T : unmanaged, IVector2State
        {
            var selfType = self.GetType();
            if (selfType != other.GetType()) return false;

            return selfType switch
            {
                VectorType.Value => self.GetValue().Equals(other.GetValue()),
                VectorType.RandomRect => self.GetValue().Equals(other.GetValue())
                                         && self.GetValue2().Equals(other.GetValue2()),
                VectorType.RandomRectStep => self.GetValue().Equals(other.GetValue())
                                             && self.GetValue2().Equals(other.GetValue2())
                                             && self.GetAdditional().Equals(other.GetAdditional()),
                VectorType.RandomCircle => self.GetValue().Equals(other.GetValue())
                                           && self.GetAdditional().Equals(other.GetAdditional()),
                _ => throw new ArgumentOutOfRangeException()
            };
        }

        public static int GetHashCodeVector2<T>(ref T self) where T : unmanaged, IVector2State
        {
            var selfType = self.GetType();
            return selfType switch
            {
                VectorType.Value => HashCode.Combine(selfType, self.GetValue()),
                VectorType.RandomRect => HashCode.Combine(selfType, self.GetValue(), self.GetValue2()),
                VectorType.RandomRectStep => HashCode.Combine(selfType, self.GetValue(), self.GetValue2(), self.GetAdditional()),
                VectorType.RandomCircle => HashCode.Combine(selfType, self.GetValue(), self.GetAdditional()),
                _ => throw new ArgumentOutOfRangeException()
            };
        }
        
        public static bool EqualsVector3<T>(ref T self, ref T other) where T : unmanaged, IVector3State
        {
            var selfType = self.GetType();
            if (selfType != other.GetType()) return false;

            return selfType switch
            {
                VectorType.Value => self.GetValue().Equals(other.GetValue()),
                VectorType.RandomRect => self.GetValue().Equals(other.GetValue())
                                         && self.GetValue2().Equals(other.GetValue2()),
                VectorType.RandomRectStep => self.GetValue().Equals(other.GetValue())
                                             && self.GetValue2().Equals(other.GetValue2())
                                             && self.GetAdditional().Equals(other.GetAdditional()),
                VectorType.RandomCircle => self.GetValue().Equals(other.GetValue())
                                           && self.GetAdditional().Equals(other.GetAdditional()),
                _ => throw new ArgumentOutOfRangeException()
            };
        }

        public static int GetHashCodeVector3<T>(ref T self) where T : unmanaged, IVector3State
        {
            var selfType = self.GetType();
            return selfType switch
            {
                VectorType.Value => HashCode.Combine(selfType, self.GetValue()),
                VectorType.RandomRect => HashCode.Combine(selfType, self.GetValue(), self.GetValue2()),
                VectorType.RandomRectStep => HashCode.Combine(selfType, self.GetValue(), self.GetValue2(), self.GetAdditional()),
                VectorType.RandomCircle => HashCode.Combine(selfType, self.GetValue(), self.GetAdditional()),
                _ => throw new ArgumentOutOfRangeException()
            };
        }
        
        public static bool EqualsVector4<T>(ref T self, ref T other) where T : unmanaged, IVector4State
        {
            var selfType = self.GetType();
            if (selfType != other.GetType()) return false;

            return selfType switch
            {
                VectorType.Value => self.GetValue().Equals(other.GetValue()),
                VectorType.RandomRect => self.GetValue().Equals(other.GetValue())
                                         && self.GetValue2().Equals(other.GetValue2()),
                VectorType.RandomRectStep => self.GetValue().Equals(other.GetValue())
                                             && self.GetValue2().Equals(other.GetValue2())
                                             && self.GetAdditional().Equals(other.GetAdditional()),
                VectorType.RandomCircle => self.GetValue().Equals(other.GetValue())
                                           && self.GetAdditional().Equals(other.GetAdditional()),
                _ => throw new ArgumentOutOfRangeException()
            };
        }

        public static int GetHashCodeVector4<T>(ref T self) where T : unmanaged, IVector4State
        {
            var selfType = self.GetType();
            return selfType switch
            {
                VectorType.Value => HashCode.Combine(selfType, self.GetValue()),
                VectorType.RandomRect => HashCode.Combine(selfType, self.GetValue(), self.GetValue2()),
                VectorType.RandomRectStep => HashCode.Combine(selfType, self.GetValue(), self.GetValue2(), self.GetAdditional()),
                VectorType.RandomCircle => HashCode.Combine(selfType, self.GetValue(), self.GetAdditional()),
                _ => throw new ArgumentOutOfRangeException()
            };
        }
        
        public static bool EqualsColor4<T>(ref T self, ref T other) where T : unmanaged, IColor4State
        {
            var selfType = self.GetType();
            if (selfType != other.GetType()) return false;

            return selfType switch
            {
                ColorType.Value => self.GetValue().Equals(other.GetValue()),
                ColorType.ThemeRef => self.GetAdditional().Equals(other.GetAdditional()),
                ColorType.RandomMinMax => self.GetValue().Equals(other.GetValue()) &&
                                          self.GetValue2().Equals(other.GetValue2()),
                _ => throw new ArgumentOutOfRangeException()
            };
        }

        public static int GetHashCodeColor4<T>(ref T self) where T : unmanaged, IColor4State
        {
            var selfType = self.GetType();
            return selfType switch
            {
                ColorType.Value => HashCode.Combine(selfType, self.GetValue()),
                ColorType.ThemeRef => HashCode.Combine(selfType, self.GetAdditional()),
                ColorType.RandomMinMax => HashCode.Combine(selfType, self.GetValue(), self.GetValue2()),
                _ => throw new ArgumentOutOfRangeException()
            };
        }
        
        public static bool EqualsColor8<T>(ref T self, ref T other) where T : unmanaged, IColor8State
        {
            var selfType1 = self.GetTypeA();
            if (selfType1 != other.GetTypeA()) return false;
            
            var selfType2 = self.GetTypeB();
            if (selfType2 != other.GetTypeB()) return false;

            return selfType1 switch
            {
                ColorType.Value => self.GetValueA1().Equals(other.GetValueA1()),
                ColorType.ThemeRef => self.GetAdditionalA().Equals(other.GetAdditionalA()),
                ColorType.RandomMinMax => self.GetValueA1().Equals(other.GetValueA1()) &&
                                          self.GetValueA2().Equals(other.GetValueA2()),
                _ => selfType2 switch
                {
                    ColorType.Value => self.GetValueB1().Equals(other.GetValueB1()),
                    ColorType.ThemeRef => self.GetAdditionalB().Equals(other.GetAdditionalB()),
                    ColorType.RandomMinMax => self.GetValueB1().Equals(other.GetValueB1()) &&
                                              self.GetValueB2().Equals(other.GetValueB2()),
                    _ => throw new ArgumentOutOfRangeException()
                }
            };
        }

        public static int GetHashCodeColor8<T>(ref T self) where T : unmanaged, IColor8State
        {
            var selfType1 = self.GetTypeA();
            var selfType2 = self.GetTypeB();
            
            var hashCode1 = selfType1 switch
            {
                ColorType.Value => HashCode.Combine(selfType1, self.GetValueA1()),
                ColorType.ThemeRef => HashCode.Combine(selfType1, self.GetAdditionalA()),
                ColorType.RandomMinMax => HashCode.Combine(selfType1, self.GetValueA1(), self.GetValueA2()),
                _ => throw new ArgumentOutOfRangeException()
            };
            var hashCode2 = selfType2 switch
            {
                ColorType.Value => HashCode.Combine(selfType2, self.GetValueB1()),
                ColorType.ThemeRef => HashCode.Combine(selfType2, self.GetAdditionalB()),
                ColorType.RandomMinMax => HashCode.Combine(selfType2, self.GetValueB1(), self.GetValueB2()),
                _ => throw new ArgumentOutOfRangeException()
            };
            return HashCode.Combine(hashCode1, hashCode2);
        }
    }
}