using UI.Base;
using UnityEngine;

namespace UI.Binders
{
    public class CameraDragViewportBinder : BaseBinder<Elements.CameraDragViewportElement>
    {
        [field: SerializeField] public Camera Camera { get; private set; }
        
        protected override void Bind(Elements.CameraDragViewportElement element)
        {
            element.Camera = Camera;
        }
    }
}