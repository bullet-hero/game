using System;
using System.Runtime.CompilerServices;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Core.Utils
{
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public static class UIMath
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 GetResolutionScreen() => new(Screen.width, Screen.height);
        
        public static float2 GetResolutionUI(this PanelSettings panelSettings)
        {
            var resolutionScreen = GetResolutionScreen();

            switch (panelSettings.scaleMode)
            {
                case PanelScaleMode.ConstantPixelSize:
                {
                    return resolutionScreen / panelSettings.scale;
                }
                case PanelScaleMode.ScaleWithScreenSize:
                {
                    var resolutionUI = new float2(panelSettings.referenceResolution.x, panelSettings.referenceResolution.y);
                    var aspectScreen = resolutionScreen.x / resolutionScreen.y;
                    
                    var match = panelSettings.match;
                    var referenceX = resolutionUI.y * aspectScreen;
                    var referenceY = resolutionUI.x / aspectScreen;
                    var horizontal = math.lerp(resolutionUI.x, referenceX, match);
                    var vertical = math.lerp(resolutionUI.y, referenceY, 1f - match);
                    return new float2(horizontal, vertical);
                }
                case PanelScaleMode.ConstantPhysicalSize:
                {
                    return resolutionScreen / (Screen.dpi / panelSettings.referenceDpi);
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }

        // Level content is authored Y up (0,0 lower-left), UI Toolkit lays out Y down: flipped here, once.
        // The anchor doubles as the element's own offset (place at anchor * parent size, translate by -anchor
        // * its size).

        /// <summary> Converts a level-space alignment (Y up, 0,0 lower-left) into the UI Toolkit
        /// fraction (Y down, 0,0 upper-left), clamped into the visible range. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 AlignmentToUIAnchor(float2 alignment) =>
            new(math.saturate(alignment.x), 1f - math.saturate(alignment.y));
    }
}