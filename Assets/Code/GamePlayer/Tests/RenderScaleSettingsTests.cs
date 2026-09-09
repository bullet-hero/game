using System.Reflection;
using BH.GamePlayer.Utils;
using NUnit.Framework;
using UnityEngine;

namespace BH.GamePlayer.Tests
{
    // Render scale is authored here but consumed by SettingsApplier, which writes it into the live
    // UniversalRenderPipelineAsset - a shared project asset whose own m_RenderScale must stay at 1.
    // Nothing enforces that pairing at compile time, so these tests pin the two properties the
    // applier relies on: a freshly created asset is inert, and no authored value can ever reach URP
    // outside the range URP accepts.
    public class RenderScaleSettingsTests
    {
        private static LevelPlayerSettings Create(float desktop, float mobile)
        {
            var settings = ScriptableObject.CreateInstance<LevelPlayerSettings>();
            Set(settings, "_desktopRenderScale", desktop);
            Set(settings, "_mobileRenderScale", mobile);
            return settings;
        }

        private static void Set(LevelPlayerSettings settings, string fieldName, float value)
        {
            var field = typeof(LevelPlayerSettings).GetField(fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(field, $"{fieldName} is gone - update this test alongside the rename");
            field.SetValue(settings, value);
        }

        /// <summary> Defaults leave rendering untouched, so the setting ships inert. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetRenderScale_Defaults_AreNeutralOnBothPlatforms()
        {
            var settings = ScriptableObject.CreateInstance<LevelPlayerSettings>();
            try
            {
                Assert.AreEqual(1f, settings.GetRenderScale(false), 1e-6f, "desktop default");
                Assert.AreEqual(1f, settings.GetRenderScale(true), 1e-6f, "mobile default");
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }

        /// <summary> Desktop and mobile are resolved independently. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetRenderScale_PicksPerPlatformValue()
        {
            var settings = Create(1f, 0.7f);
            try
            {
                Assert.AreEqual(1f, settings.GetRenderScale(false), 1e-6f, "desktop");
                Assert.AreEqual(0.7f, settings.GetRenderScale(true), 1e-6f, "mobile");
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }

        /// <summary> An out-of-range authored value is clamped, never forwarded to URP as-is. </summary>
        [Test]
        [TestCase(0f, LevelPlayerSettings.MinRenderScale)]
        [TestCase(-5f, LevelPlayerSettings.MinRenderScale)]
        [TestCase(9f, LevelPlayerSettings.MaxRenderScale)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetRenderScale_ClampsIntoUrpRange(float authored, float expected)
        {
            var settings = Create(authored, authored);
            try
            {
                Assert.AreEqual(expected, settings.GetRenderScale(false), 1e-6f, "desktop");
                Assert.AreEqual(expected, settings.GetRenderScale(true), 1e-6f, "mobile");
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }

        #region Composition

        // THE DEVICE'S SCALE AND THE PLAYER'S COMPOSE BY MULTIPLICATION, which is the decision that
        // let a player-facing render-scale control ship without re-tuning either platform: the
        // player's default is 1.0, so the composed answer is the authored one to the bit. It lived
        // inline in Services.Root's DisplayApplier, i.e. in an assembly whose only way to check it
        // was to run the game.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Compose_WithTheShippedPlayerDefault_ChangesNothing()
        {
            Assert.AreEqual(0.7f, RenderScaleUtils.Compose(0.7f, 1f), 1e-6f);
            Assert.AreEqual(1f, RenderScaleUtils.Compose(1f, 1f), 1e-6f);
        }

        // Either half being neutral leaves the other one's answer alone, which is what makes the
        // two independently meaningful.
        [TestCase(1f, 0.5f, 0.5f)]
        [TestCase(0.5f, 1f, 0.5f)]
        [TestCase(0.8f, 0.5f, 0.4f)]
        [TestCase(0.5f, 2f, 1f)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Compose_MultipliesTheTwo(float device, float player, float expected)
        {
            Assert.AreEqual(expected, RenderScaleUtils.Compose(device, player), 1e-6f);
        }

        // A player asking for more than URP takes must not reach the asset with it - the write
        // clamps too, but composing above the ceiling and clamping at the last moment would make the
        // logged number and the applied one disagree.
        [TestCase(1f, 100f, LevelPlayerSettings.MaxRenderScale)]
        [TestCase(2f, 2f, LevelPlayerSettings.MaxRenderScale)]
        [TestCase(1f, 0f, LevelPlayerSettings.MinRenderScale)]
        [TestCase(0.01f, 0.01f, LevelPlayerSettings.MinRenderScale)]
        [TestCase(1f, -1f, LevelPlayerSettings.MinRenderScale)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Compose_ClampsIntoUrpRange(float device, float player, float expected)
        {
            Assert.AreEqual(expected, RenderScaleUtils.Compose(device, player), 1e-6f);
        }

        // Order cannot matter, and stating it is what stops a later "device wins" special case from
        // being added quietly.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Compose_IsSymmetric()
        {
            Assert.AreEqual(RenderScaleUtils.Compose(0.6f, 0.9f),
                RenderScaleUtils.Compose(0.9f, 0.6f), 1e-6f);
        }

        #endregion
    }
}
