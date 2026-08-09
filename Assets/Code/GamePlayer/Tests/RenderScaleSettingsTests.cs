using System.Reflection;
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
    }
}
