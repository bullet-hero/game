using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.Shared.Search.Views
{
    // One rectangle, two exclusive fillings (Image for textures; Painter2D canvas for shapes, eases, themes).
    // Canvases are POOLED BY TYPE per slot: a rebind per scrolled frame must not allocate.
    // It never interprets what it shows; domain-specific picture logic stays with the provider.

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

        // TWO OVERLOADS: `Image` keeps two properties that do not clear each other, so each setter clears
        // the other. Texture = a level's own content (never vector); VectorImage = the project's .svg icons.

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
