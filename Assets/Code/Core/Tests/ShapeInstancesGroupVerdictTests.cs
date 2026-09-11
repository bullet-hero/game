using System;
using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Models.Values;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using BH.SDK.Rules;

namespace BH.Core.Tests
{
    // The cached half of the Auto verdict. Resolution itself is covered by ShapeShaderResolverTests;
    // what is pinned here is the cache's own contract - it updates what exists and invents nothing -
    // because a resync runs against objects that legitimately have no entry (anything living in a
    // Prefab template) and an indexer write would mint a verdict for an id nothing renders.

    public class ShapeInstancesGroupVerdictTests
    {
        private const int Framerate = 60;
        private static readonly TextureResourceId OpaqueTexture = new(-1);

        private static ShapeInstancesGroup MakeGroup(bool textureOpaque)
        {
            var group = new ShapeInstancesGroup(8, 32, 8, 8);
            group.ResourceId2TextureOpaque.Add(OpaqueTexture, textureOpaque);
            return group;
        }

        private static ShapeObject MakeShape(int id, float alpha)
        {
            var shape = new ShapeObject { ObjectId = new ObjectId(id), TextureResourceId = OpaqueTexture };
            shape.Colors.Add(new Color4Key(new Color4Value(1f, 1f, 1f, alpha), FrameRules.MinFrame));
            return shape;
        }

        private static NativeHashMap<ThemeId, ThemeMatrix> MakeThemes()
        {
            var themes = new NativeHashMap<ThemeId, ThemeMatrix>(1, Allocator.Temp);
            themes.Add(new ThemeId(Guid.NewGuid()), new ThemeMatrix(new float4(1f, 1f, 1f, 1f)));
            return themes;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddDefault_OpaqueData_StoresOpaqueVerdict()
        {
            using var group = MakeGroup(textureOpaque: true);
            using var themes = MakeThemes();
            var shape = MakeShape(1, alpha: 1f);

            group.AddDefault(shape, Framerate, themes);

            Assert.IsTrue(group.Shaders[shape.ObjectId]);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddDefault_TranslucentTexture_StoresTransparentVerdict()
        {
            using var group = MakeGroup(textureOpaque: false);
            using var themes = MakeThemes();
            var shape = MakeShape(1, alpha: 1f);

            group.AddDefault(shape, Framerate, themes);

            Assert.IsFalse(group.Shaders[shape.ObjectId]);
        }

        // What a create operation actually produces: no colour keyframes (empty = defaults = alpha
        // 1), no UV track, and no texture at all - nothing in that object can be translucent, so it
        // belongs on the opaque path from the first frame. Registering Null as opaque mirrors
        // production exactly: the "no image" entry is registered like any other texture and
        // IsFormatOpaque answers true for a texture that does not exist.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddDefault_FreshlyCreatedObject_IsOpaque()
        {
            using var group = MakeGroup(textureOpaque: true);
            group.ResourceId2TextureOpaque.Add(TextureResourceId.Null, true);
            using var themes = MakeThemes();
            var shape = new ShapeObject { ObjectId = new ObjectId(1) };

            Assert.AreEqual(TextureResourceId.Null, shape.TextureResourceId); // the SDK default this rests on

            group.AddDefault(shape, Framerate, themes);

            Assert.IsTrue(group.Shaders[shape.ObjectId]);
        }

        // The whole point of the hybrid invalidation: an edit lands on the model and the cache has
        // to follow, without a level reload.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ResolveShader_AfterAlphaEdit_FlipsTheVerdict()
        {
            using var group = MakeGroup(textureOpaque: true);
            using var themes = MakeThemes();
            var shape = MakeShape(1, alpha: 1f);

            group.AddDefault(shape, Framerate, themes);
            Assert.IsTrue(group.Shaders[shape.ObjectId]);

            shape.Colors.Clear();
            shape.Colors.Add(new Color4Key(new Color4Value(1f, 1f, 1f, 0.5f), FrameRules.MinFrame));
            group.ResolveShader(shape, themes);

            Assert.IsFalse(group.Shaders[shape.ObjectId]);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ResolveShader_AfterUndoingTheEdit_FlipsBack()
        {
            using var group = MakeGroup(textureOpaque: true);
            using var themes = MakeThemes();
            var shape = MakeShape(1, alpha: 0.5f);

            group.AddDefault(shape, Framerate, themes);
            Assert.IsFalse(group.Shaders[shape.ObjectId]);

            shape.Colors.Clear();
            shape.Colors.Add(new Color4Key(new Color4Value(1f, 1f, 1f, 1f), FrameRules.MinFrame));
            group.ResolveShader(shape, themes);

            Assert.IsTrue(group.Shaders[shape.ObjectId]);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ResolveShader_ExplicitShaderType_OverridesTheData()
        {
            using var group = MakeGroup(textureOpaque: true);
            using var themes = MakeThemes();
            var shape = MakeShape(1, alpha: 0.5f);

            group.AddDefault(shape, Framerate, themes);
            Assert.IsFalse(group.Shaders[shape.ObjectId]);

            shape.ShaderType = ShaderType.Opaque;
            group.ResolveShader(shape, themes);

            Assert.IsTrue(group.Shaders[shape.ObjectId]);
        }

        // Inframe objects carry no ShapeObject to resolve from, so their verdict is whatever the
        // caller states. The default has to stay transparent: every editor overlay - gizmo handles,
        // selection borders, marching ants - is drawn on alpha, and they are the majority of the
        // callers. Only a caller that knows it draws at alpha 1 (the menu background) opts out.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddInframe_ByDefault_IsTransparent()
        {
            using var group = MakeGroup(textureOpaque: true);
            var objectId = new ObjectId(1);

            group.AddInframe(objectId, ShapeId.Square.Fill, ShapeId.Null, OpaqueTexture, new float4(1f, 1f, 1f, 1f));

            Assert.IsFalse(group.Shaders[objectId]);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddInframe_RequestedOpaque_StoresOpaqueVerdict()
        {
            using var group = MakeGroup(textureOpaque: true);
            var single = new ObjectId(1);
            var matrix = new ObjectId(2);

            group.AddInframe(single, ShapeId.Square.Fill, ShapeId.Null, OpaqueTexture, new float4(1f, 1f, 1f, 1f), opaque: true);
            group.AddInframe(matrix, ShapeId.Square.Fill, ShapeId.Null, OpaqueTexture, new float4x4(1f), opaque: true);

            Assert.IsTrue(group.Shaders[single]);
            Assert.IsTrue(group.Shaders[matrix]);
        }

        // An object inside a Prefab template reaches a resync routinely and has no entry of its
        // own. Minting one here would leave a verdict nothing renders and nothing ever removes.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ResolveShader_UnknownObject_AddsNothing()
        {
            using var group = MakeGroup(textureOpaque: true);
            using var themes = MakeThemes();

            group.ResolveShader(MakeShape(42, alpha: 1f), themes);

            Assert.AreEqual(0, group.Shaders.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ResolveShader_NullObject_DoesNotThrow()
        {
            using var group = MakeGroup(textureOpaque: true);
            using var themes = MakeThemes();

            Assert.DoesNotThrow(() => group.ResolveShader(null, themes));
        }

        // Editor overlays live on alpha and are never opaque, whatever their texture says.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddInframe_IsAlwaysTransparent()
        {
            using var group = MakeGroup(textureOpaque: true);
            var objectId = new ObjectId(-1);

            group.AddInframe(objectId, ShapeId.Square.Fill, ShapeId.Null, OpaqueTexture, new float4(1f, 1f, 1f, 1f));

            Assert.IsFalse(group.Shaders[objectId]);
        }
    }
}
