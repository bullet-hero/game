using System;
using System.Runtime.CompilerServices;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Core.Utils
{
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
    }
}