using System.Reflection;
using LightSide;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BH.GamePlayer.Tests
{
    // What TextCharacterCache claims, asserted against the real UniText pipeline instead of against
    // the shape of our own code: a UniTextWorld that is enabled but drawn by nobody - zero scale,
    // zero alpha, a 0x0 rect, off every camera, i.e. exactly the CacheText prefab - rasterizes its
    // whole string into the shared glyph atlas, and the drawn text that asks for those characters
    // later adds nothing to it.
    //
    // Two mechanics behind that, both read out of UniText 3.7.2 and both load bearing: rasterization
    // is driven by Canvas.preWillRenderCanvases/willRenderCanvases (UniTextBase_Parallel), never by a
    // camera drawing the object, and the glyph set is collected from the SHAPED RUNS
    // (GlyphBatchRasterizer.Collect) rather than from the generated mesh - so a degenerate rect
    // cannot drop glyphs from the warm-up. Canvas.ForceUpdateCanvases is therefore what stands in for
    // a frame here; outside play mode nothing else fires those callbacks, which is why
    // CoreLoop.RequestEditorFrame calls exactly it.

    /// <summary> Pins that a hidden, unrendered UniTextWorld warms the glyph atlas and that a drawn
    /// text reuses what it warmed. </summary>
    public class GlyphAtlasWarmTests
    {
        private const string FontPath = "Assets/Art/Fonts/Presets/Play-Regular.asset";

        // Cyrillic the font covers and nothing else in an editor session draws. The atlas is
        // process-global, so a common alphabet would be warm before the test starts and every delta
        // below would read zero.
        private const string Sample = "ЖФЩЪЭЮЯ";
        private const string ColdSample = "ЁЂЃЄЅІЇ";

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
            Pump();
        }

        // The number of live entries is what every assertion below reads, and it is the ONLY signal
        // of the three on offer that holds. The other two were tried and abandoned, both for reasons
        // worth knowing before anyone "simplifies" this:
        //
        // - UniTextFont.HasGlyphInAtlas (and TryGetEntry over GlyphAtlas.MakeKey, which is the same
        //   answer by hand) reports false for glyphs a warm-up has demonstrably just added. Both the
        //   variation hash and the glyph indices differ between what the render wrote and what the
        //   asset answers afterwards - measured, v=4/g=493..518 written against v=6/g=511..549 read
        //   back - because the font's runtime is re-created underneath and re-numbers. See
        //   docs/other/UNITEXT_PREWARM_API_PROPOSAL.md.
        // - GpuAtlas.GetStats' upload counters stay at zero here: outside play mode the GPU upload
        //   path answers NotInitialized and every flush yields, so nothing is ever counted as
        //   uploaded even though the entries exist.
        //
        // GpuAtlas<T> exposes no public entry count, so the count itself is reached by reflection.
        // GlyphAtlas and GetStats are named directly - that is what the LightSide.Core reference on
        // this assembly is for - and only this one field cannot be.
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

        private static void Pump()
        {
            for (var i = 0; i < 4; i++) Canvas.ForceUpdateCanvases();
        }

        // Mirrors CacheText.prefab - if that prefab changes, this is what says whether the change
        // cost the warm-up anything.
        //
        // The content goes through the Text SETTER rather than SetText, and only after the component
        // has been ticked once, which is an editor-only concern with a real cost: adding a component
        // in edit mode runs its Reset, which writes UniText's own placeholder into the serialized
        // field through SetSource(fromBuffer: false). That clears the flag SetText sets, so a SetText
        // issued before the Reset settles is silently replaced by the placeholder and every delta
        // below would measure the placeholder's glyphs. Play mode instantiates a prefab and runs no
        // Reset, so TextCharacterCache's own SetText is unaffected.
        //
        // The FONT, by contrast, is assigned BEFORE that first tick, and the order is what makes
        // this test measure anything at all: a Font set on a component that has already been
        // through one canvas update is silently ignored - the component goes on shaping with
        // UniText's default font for the rest of its life, and neither re-assigning the same font
        // nor clearing it to null and back recovers it. Nothing about that is visible in the
        // component: Font reports the asset it was given. It surfaces in the atlas instead,
        // because a key is (varHash48, glyphIndex) and varHash48 is DefaultVarHash(FontDataHash) -
        // a PROCESS-UNIQUE RUNTIME ID (UniTextFont.Core.AllocateRuntimeFontId), not a hash of the
        // font's bytes - so two fonts can never share a key and a warm-up done under the wrong one
        // is indistinguishable from no warm-up at all. Measured with the assignment after the
        // pump: the slot warmed Play-Regular, the drawn text rasterized the same seven characters
        // into the default font's key space, +7 entries on a 7-character sample.
        private UniTextWorld CreateWarmSlot(string text)
        {
            _slot = new GameObject("WarmSlot", typeof(RectTransform));
            _slot.hideFlags = HideFlags.HideAndDontSave;
            _slot.transform.localScale = Vector3.zero;

            var slot = _slot.AddComponent<UniTextWorld>();
            slot.color = new Color(1f, 1f, 1f, 0f);
            slot.RaycastTarget = false;
            slot.Font = _font;
            slot.FontSize = 1f;
            Pump();

            slot.Text = text;
            Pump();
            return slot;
        }

        // Same font-before-the-first-pump rule as CreateWarmSlot, and here it is what the whole
        // reuse assertion rests on.
        private UniTextWorld CreateDrawnText(string text)
        {
            _drawn = new GameObject("DrawnText", typeof(RectTransform));
            _drawn.hideFlags = HideFlags.HideAndDontSave;
            ((RectTransform)_drawn.transform).sizeDelta = new Vector2(4000f, 400f);

            var drawn = _drawn.AddComponent<UniTextWorld>();
            drawn.Font = _font;
            drawn.FontSize = 48f;
            drawn.WordWrap = false;
            Pump();

            drawn.Text = text;
            Pump();
            return drawn;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void HiddenWorldText_RasterizesIntoTheAtlas()
        {
            var before = AtlasEntryCount();
            var slot = CreateWarmSlot(Sample);
            var after = AtlasEntryCount();

            Assert.That(after, Is.GreaterThan(before),
                $"A hidden warm slot rasterized nothing (text='{slot.Text}').");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void DrawnText_ReusesWhatTheWarmSlotRasterized()
        {
            // The whole point of TextCharacterCache in one assertion: the frame a level's text first
            // appears must add nothing to the atlas. The cold half is the control - without it a
            // pipeline that rasterized nothing at all would also "pass".
            CreateWarmSlot(Sample);
            var warmed = AtlasEntryCount();

            var drawn = CreateDrawnText(Sample);
            Assert.That(AtlasEntryCount(), Is.EqualTo(warmed),
                "The drawn text re-rasterized characters the warm slot had already taken.");

            drawn.Text = ColdSample;
            Pump();
            Assert.That(AtlasEntryCount(), Is.GreaterThan(warmed),
                "Unwarmed characters cost nothing either - the measurement is not measuring anything.");
        }
    }
}