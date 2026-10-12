using System;
using System.Collections.Generic;
using System.Linq;
using BH.Core;
using BH.GameEditor.Agent;
using BH.GameEditor.Base;
using BH.GameEditor.Operations.Objects;
using BH.SDK.Models;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Models.Resources;
using BH.SDK.Services.Shapes;

namespace BH.Services.GameEditor.Agent.Steps
{
    /// <summary> <c>shape</c>: which geometry a shape object draws, what it hits with, its texture and/or its
    /// shader. A shape or a collider is a guid, a catalog name, a level shape's name or a <c>shapedef</c>
    /// <c>$ref</c>; a collider may be "none" or "same" (the drawn shape). </summary>
    public sealed class ShapeStep : AgentStep
    {
        public AgentObjectRef Target;
        public string Shape;
        public string Collider;
        public string Texture;
        public ShaderType? Shader;

        /// <summary> The collider value that removes the hitbox. </summary>
        public const string NoCollider = "none";

        /// <summary> The collider value that hits with exactly what is drawn. </summary>
        public const string SameCollider = "same";

        public override string Verb => "shape";

        public override bool TryPrepare(AgentStepContext ctx, Level level, LevelMeta meta, ref LevelState state,
            List<LevelEditorOperation> children, out string error)
        {
            if (!ctx.TryResolveObject(Target, out var id, out var obj, out error)) return false;
            if (obj is not ShapeObject shapeObject)
            {
                error = $"{Target} is not a shape object.";
                return false;
            }

            var drawn = shapeObject.ShapeId;
            if (Shape != null)
            {
                if (!TryFindShape(level, Shape, out drawn, out error, ctx)) return false;

                var shapeOperation = ctx.Pool.Get<OpLevelObjectShapeId>();
                shapeOperation.Init(id, drawn);
                children.Add(shapeOperation);
            }

            if (Collider != null)
            {
                var colliderId = ShapeId.Null;
                if (string.Equals(Collider, SameCollider, StringComparison.OrdinalIgnoreCase)) colliderId = drawn;
                else if (!string.Equals(Collider, NoCollider, StringComparison.OrdinalIgnoreCase)
                         && !TryFindShape(level, Collider, out colliderId, out error, ctx))
                    return false;

                var colliderOperation = ctx.Pool.Get<OpLevelObjectColliderId>();
                colliderOperation.Init(id, colliderId);
                children.Add(colliderOperation);
            }

            if (Texture != null)
            {
                if (!TryFindTexture(level, Texture, out var textureId, out error)) return false;

                var textureOperation = ctx.Pool.Get<OpLevelObjectTextureId>();
                textureOperation.Init(id, textureId);
                children.Add(textureOperation);
            }

            if (Shader.HasValue)
            {
                var shaderOperation = ctx.Pool.Get<OpLevelObjectShaderType>();
                shaderOperation.Init(id, Shader.Value);
                children.Add(shaderOperation);
            }

            return true;
        }

        /// <summary> Resolves a guid, a catalog name, a level shape's name or (with <paramref name="ctx"/>) a
        /// <c>shapedef</c> ref to a shape the level can draw. </summary>
        public static bool TryFindShape(Level level, string text, out ShapeId shapeId, out string error,
            AgentStepContext ctx = null)
        {
            error = null;
            shapeId = ShapeId.Null;

            if (text.StartsWith(AgentObjectRef.RefPrefix.ToString()))
            {
                if (ctx != null && ctx.TryResolveShapeRef(text, out shapeId)) return true;

                error = $"{text} names no shape a shapedef earlier in this batch defined.";
                return false;
            }

            if (Guid.TryParse(text, out var guid))
            {
                shapeId = new ShapeId(guid);
                if (level.Resources.CompositeShapes.ContainsKey(shapeId)
                    || ShapeCatalogService.TryDecode(shapeId, out _))
                    return true;

                error = $"shape {text} is neither a built-in shape nor one this level defines.";
                return false;
            }

            foreach (var parameters in ShapeCatalogService.EnumerateCatalog())
            {
                if (!string.Equals(ShapeCatalogService.GetName(parameters), text, StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(ShapeCatalogService.GetConstantName(parameters), text,
                        StringComparison.OrdinalIgnoreCase))
                    continue;

                shapeId = ShapeCatalogService.ToShapeId(parameters);
                return true;
            }

            var named = level.Resources.CompositeShapes
                .Where(p => string.Equals(p.Value?.ShapeName, text, StringComparison.OrdinalIgnoreCase))
                .Select(p => p.Key).ToList();
            if (named.Count == 1)
            {
                shapeId = named[0];
                return true;
            }

            error = named.Count > 1
                ? $"{named.Count} level shapes are named \"{text}\"; give the id " +
                  $"({string.Join(", ", named.Select(n => n.value))})."
                : $"no shape is named \"{text}\"; give a shape id (shapes_find lists them).";
            return false;
        }

        /// <summary> A texture of the level by id, by the file name it was imported from, or "none".
        /// </summary>
        public static bool TryFindTexture(Level level, string text, out TextureResourceId textureId, out string error)
        {
            error = null;
            textureId = TextureResourceId.Null;
            if (string.Equals(text, NoCollider, StringComparison.OrdinalIgnoreCase)) return true;

            var textures = level.Resources.Textures;
            if (int.TryParse(text, out var number))
            {
                textureId = new TextureResourceId(number);
                if (textures.ContainsKey(textureId)) return true;

                error = $"there is no texture {number}; resources_list textures prints them.";
                return false;
            }

            var named = textures.Where(p => string.Equals(FileName(p.Value), text, StringComparison.OrdinalIgnoreCase))
                .Select(p => p.Key).ToList();
            if (named.Count == 1)
            {
                textureId = named[0];
                return true;
            }

            error = named.Count > 1
                ? $"{named.Count} textures come from \"{text}\"; give the id."
                : $"no texture is named \"{text}\"; resource_import adds one, resources_list textures prints them.";
            return false;
        }

        /// <summary> The file a resource was imported from, as resources_list prints it. </summary>
        public static string FileName(Resource resource)
        {
            if (resource?.Sources == null || resource.Sources.Count == 0) return string.Empty;

            var uri = resource.Sources[0].Uri ?? string.Empty;
            var cut = uri.LastIndexOfAny(new[] { '/', '\\' });
            return cut >= 0 ? uri.Substring(cut + 1) : uri;
        }
    }
}