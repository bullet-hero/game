using BH.SDK.Models.Primitives.Resources;
using LightSide;
using UnityEngine;

namespace BH.Core.Models.Scriptables
{
    [CreateAssetMenu(menuName = "Game/Presets/" + nameof(FontResourceScriptable),
        fileName = nameof(FontResourceScriptable))]
    public class FontResourceScriptable : ScriptableObject
    {
        [SerializeField] private FontResourceId _fontResourceId;
        public FontResourceId FontResourceId => _fontResourceId;
        [SerializeField] private UniTextFont _font;
        public UniTextFont Font => _font;
    }
}