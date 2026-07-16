using System;

namespace BH.GameEditor.Composites
{
    /// <summary>
    /// Generic editor for one of the SDK's polymorphic "Value" interfaces (IFloat/IVector2/
    /// IColor/...) - a dropdown switches which concrete variant (Value/RandomMinMax/...) is being
    /// edited, and the matching fields underneath edit it. Deliberately Operation-agnostic: it
    /// only ever produces brand-new TValue instances via ValueChanged - the owner (an
    /// InspectorKeyXxxView track view) decides how to turn that into an Execute(...) call. This
    /// is what lets the same view be reused unmodified across every track sharing that shape
    /// (e.g. Rotation and FontSize both IFloat).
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
