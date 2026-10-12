using System;
using System.Collections.Generic;
using BH.Core;
using BH.GameEditor.Agent;
using BH.GameEditor.Base;
using BH.GameEditor.Operations.Objects;
using BH.SDK.Models;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Services.Shapes;

namespace BH.Services.GameEditor.Agent.Steps
{
    /// <summary> <c>shape</c>: which geometry a shape object draws, what it hits with, and/or its shader. A
    /// shape or a collider is a guid or a catalog name, built-in or the level's; a collider may be "none".
    /// </summary>
    public sealed class ShapeStep : AgentStep
    {
        public AgentObjectRef Target;
        public string Shape;
        public string Collider;
        public ShaderType? Shader;

        /// <summary> The collider value that removes the hitbox. </summary>
        public const string NoCollider = "none";

        public override string Verb => "shape";

        public override bool TryPrepare(AgentStepContext ctx, Level level, LevelMeta meta, ref LevelState state,
            List<LevelEditorOperation> children, out string error)
        {
            if (!ctx.TryResolveObject(Target, out var id, out var obj, out error)) return false;
            if (obj is not ShapeObject)
            {
                error = $"{Target} is not a shape object.";
                return false;
            }

            if (Shape != null)
            {
                if (!TryFindShape(level, Shape, out var shapeId, out error)) return false;

                var shapeOperation = ctx.Pool.Get<OpLevelObjectShapeId>();
                shapeOperation.Init(id, shapeId);
                children.Add(shapeOperation);
            }

            if (Collider != null)
            {
                var colliderId = ShapeId.Null;
                if (!string.Equals(Collider, NoCollider, StringComparison.OrdinalIgnoreCase)
                    && !TryFindShape(level, Collider, out colliderId, out error))
                    return false;

                var colliderOperation = ctx.Pool.Get<OpLevelObjectColliderId>();
                colliderOperation.Init(id, colliderId);
                children.Add(colliderOperation);
            }

            if (Shader.HasValue)
            {
                var shaderOperation = ctx.Pool.Get<OpLevelObjectShaderType>();
                shaderOperation.Init(id, Shader.Value);
                children.Add(shaderOperation);
            }

            return true;
        }

        /// <summary> Resolves a guid or a catalog name to a shape the level can draw. </summary>
        public static bool TryFindShape(Level level, string text, out ShapeId shapeId, out string error)
        {
            error = null;
            shapeId = ShapeId.Null;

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

            error = $"no shape is named \"{text}\"; give a shape id (shapes_find lists them).";
            return false;
        }
    }
}
