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

        // The two coordinate systems disagree on one axis and on one axis only: level content is
        // authored with Y up (BH.Shared.alignment - 0,0 is the lower-left corner), UI Toolkit lays out
        // with Y down. Flipping it here rather than at every call site is what lets a screen expose the
        // editor's own alignment presets and mean the same thing by them.
        //
        // The returned anchor doubles as the element's own offset: place it at anchor * parent size,
        // then translate by -anchor * its own size, and 0,0 pins the element's lower-left corner to the
        // parent's while 1,1 pins its upper-right one - the same "which point of me lands on which
        // point of you" that RectObject's Pivot/Anchors express.

        /// <summary> Converts a level-space alignment (Y up, 0,0 lower-left) into the UI Toolkit
        /// fraction (Y down, 0,0 upper-left), clamped into the visible range. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 AlignmentToUIAnchor(float2 alignment) =>
            new(math.saturate(alignment.x), 1f - math.saturate(alignment.y));
    }
}