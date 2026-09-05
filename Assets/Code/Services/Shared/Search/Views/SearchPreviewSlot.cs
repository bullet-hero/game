using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.Shared.Search.Views
{
    // One rectangle, two mutually exclusive ways of filling it. A search result may be a texture (an
    // Image), a shape or an ease curve (a Painter2D canvas), a theme (a grid of colour swatches) or a
    // font (a text sample) - and the palette mixes those domains in ONE list, so a row cannot know at
    // construction which kind it will be handed. Both live in the same slot, absolutely positioned
    // over each other, and showing one hides the other.
    //
    // Canvases are POOLED BY TYPE inside the slot rather than created per bind. A virtualised ListView
    // rebinds rows continuously while scrolling, and `new ShapePreviewCanvas(...)` per bind is an
    // allocation per row per scrolled frame. The pool is per slot, not global: a slot shows one canvas
    // at a time and reuses its own, so nothing has to be returned.
    //
    // The slot never interprets what it shows. A provider hands it a texture or a canvas it built
    // itself; everything specific to a domain - a UV sub-rect, a triangle list, a colour matrix -
    // stays with the provider that knows about it.

    /// <summary> A fixed rectangle showing either an image or a Painter2D canvas, never both. </summary>
    public class SearchPreviewSlot : VisualElement
    {
        public const string UssClassName = "search-preview";

        private readonly Image _image;
        private readonly VisualElement _canvasHost;
        private readonly Dictionary<Type, VisualElement> _canvasPool = new();

        private VisualElement _activeCanvas;

        public SearchPreviewSlot()
        {
            AddToClassList(UssClassName);
            pickingMode = PickingMode.Ignore;

            _image = new Image { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            Stretch(_image);
            Add(_image);

            _canvasHost = new VisualElement { pickingMode = PickingMode.Ignore };
            Stretch(_canvasHost);
            Add(_canvasHost);

            SetEmpty();
        }

        private static void Stretch(VisualElement element)
        {
            element.style.position = Position.Absolute;
            element.style.top = 0;
            element.style.right = 0;
            element.style.bottom = 0;
            element.style.left = 0;
        }

        // TWO OVERLOADS BECAUSE A SLOT SHOWS TWO KINDS OF PICTURE, and `Image` keeps them in two
        // separate properties that do not clear each other: a slot that drew a level cover and is
        // then handed an icon would draw both, the stale texture winning. So each setter clears the
        // other property, and the pair is the only place that has to know it.
        //
        // The texture overload is what a LEVEL'S OWN content needs - a cover loaded from a folder,
        // a texture resource, an atlas sub-rect - and none of that can be vector. The VectorImage
        // one is for the project's own icon set, which is entirely .svg now.

        /// <summary> Shows a texture, optionally only a sub-rect of it (an atlas entry's UV). </summary>
        public void SetImage(Texture texture, Rect? uv = null)
        {
            HideCanvas();

            _image.vectorImage = null;
            _image.image = texture;
            if (uv.HasValue) _image.uv = uv.Value;
            _image.style.display = texture != null ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary> Shows one of the project's own icons. </summary>
        public void SetImage(VectorImage vector)
        {
            HideCanvas();

            _image.image = null;
            _image.vectorImage = vector;
            _image.style.display = vector != null ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>
        /// Shows the slot's own instance of <typeparamref name="TCanvas"/>, creating it on first use
        /// and reusing it afterwards. <paramref name="configure"/> runs on the instance every time.
        /// </summary>
        public TCanvas SetCanvas<TCanvas>(Func<TCanvas> factory, Action<TCanvas> configure)
            where TCanvas : VisualElement
        {
            _image.style.display = DisplayStyle.None;
            _image.image = null;

            if (!_canvasPool.TryGetValue(typeof(TCanvas), out var pooled))
            {
                pooled = factory();
                Stretch(pooled);
                pooled.pickingMode = PickingMode.Ignore;
                _canvasPool[typeof(TCanvas)] = pooled;
                _canvasHost.Add(pooled);
            }

            if (!ReferenceEquals(_activeCanvas, pooled)) HideCanvas();

            var canvas = (TCanvas)pooled;
            configure?.Invoke(canvas);

            canvas.style.display = DisplayStyle.Flex;
            _canvasHost.style.display = DisplayStyle.Flex;
            _activeCanvas = canvas;

            return canvas;
        }

        /// <summary> Shows nothing - a result whose domain has no picture to offer. </summary>
        public void SetEmpty()
        {
            HideCanvas();
            _image.image = null;
            _image.vectorImage = null;
            _image.style.display = DisplayStyle.None;
        }

        private void HideCanvas()
        {
            if (_activeCanvas != null) _activeCanvas.style.display = DisplayStyle.None;
            _activeCanvas = null;
            _canvasHost.style.display = DisplayStyle.None;
        }
    }
}
