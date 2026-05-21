using System;
using System.Runtime.CompilerServices;
using BH.SDK.Models.Enum.Values;
using Core.Models.Interfaces;

namespace Core.Extensions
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
                ColorType.RandomMinMax => self.GetValue().Equals(other.GetValue())
                                          && self.GetValue2().Equals(other.GetValue2()),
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
    }
}