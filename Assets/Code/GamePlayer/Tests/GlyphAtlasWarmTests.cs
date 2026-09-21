using System.Reflection;
using LightSide;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BH.GamePlayer.Tests
{
    // What TextCharacterCache claims, asserted against the real UniText pipeline instead of against
    // the shape of our own code: a hidden text component that nothing draws rasterizes its whole
    // string into the shared glyph atlas, and the drawn text that asks for those characters later
    // adds nothing to it.
    //
    // Two mechanics behind that, both load bearing: rasterization is driven by
    // Canvas.preWillRenderCanvases/willRenderCanvases (UniTextBase_Parallel), never by a camera
    // drawing the object, so Canvas.ForceUpdateCanvases is what stands in for a frame here - outside
    // play mode nothing else fires those callbacks. And an atlas entry is REFERENCE COUNTED by the
    // components using it: destroying the last component that asked for a glyph takes the entry back
    // out, which is why every measurement below happens with the warm slot still alive and why the
    // whole atlas reads back empty after TearDown.
    //
    // WHAT THE WARM SLOT IS MIRRORS TextCharacterCache.CreateSlot, and it is a canvasless UniText
    // rather than the zero-scale UniTextWorld this fixture used to build. That component stopped
    // rasterizing anything in UniText 3.8.3 and the fixture is what found it - read the header of
    // TextCharacterCache for the mechanism. Keep the two in step: a warm slot this test builds
    // differently from the one the game builds pins nothing.
    //
    // ONE PUMP IS NOT A FRAME. Collection, rasterization and the atlas write land across several
    // canvas updates, so every count here is taken through Settle rather than after a fixed number
    // of them; the fixed four this fixture used to pump measured the atlas before the pipeline had
    // finished with it and read every delta as zero.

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

        // Mirrors TextCharacterCache.CreateSlot - if that changes, this is what says whether the
        // change cost the warm-up anything.
        //
        // The component is left with NO text and the caller sets it, which is an editor-only concern
        // with a real cost: adding a component in edit mode runs its Reset, which writes UniText's own
        // placeholder into the serialized field through SetSource(fromBuffer: false). Those
        // placeholder glyphs reach the atlas like any others, so a measurement taken across the
        // creation would be counting them. Clearing the text here, before the baseline is read, is
        // what keeps every delta below the sample's own. Play mode instantiates a prefab and runs no
        // Reset, so TextCharacterCache's own SetText is unaffected.
        //
        // The FONT, by contrast, is assigned BEFORE the first pump, and the order is what makes this
        // test measure anything at all: a Font set on a component that has already been through one
        // canvas update is silently ignored - the component goes on shaping with UniText's default
        // font for the rest of its life, and neither re-assigning the same font nor clearing it to
        // null and back recovers it. Nothing about that is visible in the component: Font reports the
        // asset it was given. It surfaces in the atlas instead, because a key is
        // (varHash48, glyphIndex) and varHash48 is DefaultVarHash(FontDataHash) - a PROCESS-UNIQUE
        // RUNTIME ID (UniTextFont.Core.AllocateRuntimeFontId), not a hash of the font's bytes - so two
        // fonts can never share a key and a warm-up done under the wrong one is indistinguishable
        // from no warm-up at all.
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
            // The whole point of TextCharacterCache in one assertion: the frame a level's text first
            // appears must add nothing to the atlas. The cold half is the control - without it a
            // pipeline that rasterized nothing at all would also "pass".
            //
            // Both components exist before the baseline is taken, so what the drawn one costs is its
            // TEXT alone - see CreateWarmSlot on the placeholder a fresh component carries.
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