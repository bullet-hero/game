using System;

// Deliberately NOT in the BH namespace: il2cpp resolves the attribute by full metadata name only.
// Required, since UnityEngine.CoreModule's copy is internal; if Unity makes it public this collides
// (CS0433) - delete this file. Compiled unconditionally; uses sit behind BH_NO_CHECKS (IL2CPP_CHECKS.md).

// ReSharper disable once CheckNamespace
namespace Unity.IL2CPP.CompilerServices
{
    /// <summary>
    /// The code generation options available for IL to C++ conversion. Enable or disable with caution.
    /// </summary>
    public enum Option
    {
        /// <summary>
        /// Code generation for null checks, on by default. Disabling it prevents the
        /// NullReferenceException; dereferencing null then usually crashes.
        /// </summary>
        NullChecks = 1,

        /// <summary>
        /// Code generation for array bounds checks, on by default. Disabling it prevents the
        /// IndexOutOfRangeException and allows unchecked reads and writes.
        /// </summary>
        ArrayBoundsChecks = 2,

        /// <summary>
        /// Code generation for divide by zero checks, off by default. Enabling it causes
        /// DivideByZeroException to be thrown from generated code.
        /// </summary>
        DivideByZeroChecks = 3,
    }

    /// <summary>
    /// Overrides one of il2cpp's global runtime checks for the assembly, type, method, property or
    /// delegate it is applied to. Only IL2CPP reads it - a Mono player and the Editor ignore it.
    /// </summary>
    [AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Struct | AttributeTargets.Class |
                    AttributeTargets.Method | AttributeTargets.Property | AttributeTargets.Delegate,
        Inherited = false, AllowMultiple = true)]
    public class Il2CppSetOptionAttribute : Attribute
    {
        public Option Option { get; }
        public object Value { get; }

        public Il2CppSetOptionAttribute(Option option, object value)
        {
            Option = option;
            Value = value;
        }
    }
}
