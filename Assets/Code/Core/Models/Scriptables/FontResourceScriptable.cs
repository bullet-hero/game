using BH.SDK.Models.Primitives.Resources;
using LightSide;
using UnityEngine;

namespace BH.Core.Models.Scriptables
{
    [CreateAssetMenu(menuName = "Game/Presets/" + nameof(FontResourceScriptable),
        fileName = nameof(FontResourceScriptable))]
    public class FontResourceScriptable : ScriptableObject
    {
        [field: SerializeField] public FontResourceId FontResourceId { get; private set; }
        [field: SerializeField] public UniTextFont Font { get; private set; }
    }
}