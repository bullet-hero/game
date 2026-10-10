using System.Reflection;
using LightSide;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BH.GamePlayer.Tests
{
    // Asserts what TextCharacterCache claims against the real UniText pipeline: a hidden text rasterizes its
    // string into the shared atlas. Entries are REFERENCE COUNTED (measure with the slot alive); counts go
    // through Settle, not a fixed pump count.

    /// <summary> Pins that a hidden, unrendered text component warms the glyph atlas and that a drawn
    /// text reuses what it warmed. </summary>
    public class GlyphAtlasWarmTests
    {
        private const string FontPath = "Assets/Art/Fonts/Presets/Play-Regular.asset";

        // Cyrillic the font covers and nothing else in an editor session draws. The atlas is
        // process-global, so a common alphabet would be warm before the test starts and every delta
        // below would read zero.
        private const string Sample = "ЖФЩЪЭЮЯ";
        private const string ColdSample = "ЁЂЃЄЅІЇ";

        /// <summary> Consecutive unchanged pumps that count as "the pipeline is done". </summary>
        private const int StablePumps = 8;

        /// <summary> Hard cap, so a pipeline that never settles fails the assertion rather than the run. </summary>
        private const int MaxPumps = 96;

        private UniTextFont _font;
        private GameObject _slot;
        private GameObject _drawn;

        [SetUp]
        public void SetUp()
        {
            _font = AssetDatabase.LoadAssetAtPath<UniTextFont>(FontPath);
            Assert.That(_font, Is.Not.Null, $"Font asset missing: {FontPath}");
        }

        [TearDown]
        public void TearDown()
        {
            if (_drawn) Object.DestroyImmediate(_drawn);
            if (_slot) Object.DestroyImmediate(_slot);
            _drawn = null;
            _slot = null;
            Settle();
        }

        // Live entry count is the only signal that holds: HasGlyphInAtlas/TryGetEntry answer false for glyphs
        // just added (the font runtime is re-created and re-numbers the keys) and GpuAtlas.GetStats uploads
        // stay zero outside play mode. Read by reflection.
        private static int AtlasEntryCount()
        {
            var atlas = GlyphAtlas.GetInstance(UniTextRenderMode.SDF);
            var entriesField = atlas.GetType().BaseType
                .GetField("entries", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(entriesField, Is.Not.Null, "GpuAtlas<T>.entries is gone - the probe needs updating.");

            var entries = entriesField.GetValue(atlas);
            if (entries == null) return 0;
            return (int)entries.GetType().GetProperty("Count").GetValue(entries);
        }

        /// <summary> Pumps canvas updates until the atlas stops moving, and returns its entry count. </summary>
        private static int Settle()
        {
            var last = AtlasEntryCount();
            var stable = 0;
            for (var pump = 0; pump < MaxPumps && stable < StablePumps; pump++)
            {
                Canvas.ForceUpdateCanvases();
                var now = AtlasEntryCount();
                stable = now == last ? stable + 1 : 0;
                last = now;
            }

            return last;
        }

        // Mirrors TextCharacterCache.CreateSlot. The text is left empty (edit-mode Reset writes a placeholder
        // whose glyphs reach the atlas) and the FONT is assigned BEFORE the first pump: one set after a
        // canvas update is silently ignored.
        private UniText CreateWarmSlot()
        {
            _slot = new GameObject("WarmSlot", typeof(RectTransform));
            _slot.hideFlags = HideFlags.HideAndDontSave;

            var slot = _slot.AddComponent<UniText>();
            slot.raycastTarget = false;
            slot.Font = _font;
            slot.FontSize = 1f;
            Settle();

            slot.Text = string.Empty;
            Settle();
            return slot;
        }

        // What a level actually draws: TextsProvider's pool is GameText.prefab, a UniTextWorld at
        // scale one. Same font-before-the-first-pump rule as CreateWarmSlot, and the same empty start.
        private UniTextWorld CreateDrawnText()
        {
            _drawn = new GameObject("DrawnText", typeof(RectTransform));
            _drawn.hideFlags = HideFlags.HideAndDontSave;
            ((RectTransform)_drawn.transform).sizeDelta = new Vector2(4000f, 400f);

            var drawn = _drawn.AddComponent<UniTextWorld>();
            drawn.Font = _font;
            drawn.FontSize = 48f;
            drawn.WordWrap = false;
            Settle();

            drawn.Text = string.Empty;
            Settle();
            return drawn;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void HiddenWorldText_RasterizesIntoTheAtlas()
        {
            var slot = CreateWarmSlot();
            var before = Settle();

            slot.Text = Sample;
            var after = Settle();

            Assert.That(after, Is.GreaterThan(before),
                $"A hidden warm slot rasterized nothing (text='{slot.Text}').");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void DrawnText_ReusesWhatTheWarmSlotRasterized()
        {
            // The whole point in one assertion: the frame a level's text first appears adds nothing to the
            // atlas. The cold half is the control.
            var slot = CreateWarmSlot();
            var drawn = CreateDrawnText();

            slot.Text = Sample;
            var warmed = Settle();

            drawn.Text = Sample;
            Assert.That(Settle(), Is.EqualTo(warmed),
                "The drawn text re-rasterized characters the warm slot had already taken.");

            drawn.Text = ColdSample;
            Assert.That(Settle(), Is.GreaterThan(warmed),
                "Unwarmed characters cost nothing either - the measurement is not measuring anything.");
        }
    }
}