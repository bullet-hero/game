using System;

namespace BH.GameEditor.Composites
{
    /// <summary>
    /// Editor for one polymorphic SDK Value interface (a dropdown switches the variant). Operation-agnostic:
    /// it emits new TValue instances via ValueChanged and the owner decides what to Execute.
    /// </summary>
    public interface IValueView<TValue> : IDisposable
    {
        bool IsBind { get; }
        void Bind(TValue value);
        void Unbind();

        /// <summary> Fires with a brand-new TValue instance whenever any field or the type dropdown changes. </summary>
        IObservable<TValue> ValueChanged { get; }
    }
}
