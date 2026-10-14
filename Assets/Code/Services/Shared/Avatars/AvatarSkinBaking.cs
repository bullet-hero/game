using System.Collections.Generic;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Services.Skins;
using Unity.Mathematics;

namespace BH.Services.Shared.Avatars
{
    // A child's scale is multiplied by its parent's axis by axis (RectTransform2D.Apply has no shear), so a
    // turned cell under the body's dash squash stretches along the wrong axis. Baked, every cell is unturned.

    /// <summary> Bakes each part's turn and mirror into a mesh of the skin's own, so the avatar draws every
    /// cell unturned and the body's squash stretches all of them alike. </summary>
    public static class AvatarSkinBaking
    {
        /// <summary> A copy of <paramref name="skin"/> whose parts are all unturned and unmirrored, each
        /// turned one drawing a baked mesh. Not a valid file: it may hold more meshes than the rules allow.
        /// </summary>
        public static AvatarSkin BakeTransforms(AvatarSkin skin)
        {
            var baked = skin.Copy();
            var made = new Dictionary<(ShapeId, int, bool), ShapeId>();

            foreach (var part in baked.Parts)
            {
                var turn = (int)math.round(part.Rotation * 1000f);
                if (turn == 0 && !part.Mirror) continue;

                var key = (part.Shape, turn, part.Mirror);
                if (!made.TryGetValue(key, out var id))
                {
                    var geometry = AvatarSkinShapes.Geometry(skin, part.Shape);
                    if (geometry == null) continue;

                    id = ShapeId.NewId();
                    baked.Meshes.Add(Transform(id, geometry.Vertices, geometry.Indices, part.Rotation, part.Mirror));
                    made[key] = id;
                }

                part.Shape = id;
                part.Rotation = 0f;
                part.Mirror = false;
            }

            return baked;
        }

        // Drawn as the avatar would: mirror, then turn counter-clockwise. A mirror flips the winding back.
        private static AvatarSkinShape Transform(ShapeId id, IReadOnlyList<Vector2Value> vertices,
            IReadOnlyList<int> indices, float rotation, bool mirror)
        {
            math.sincos(math.radians(rotation), out var sin, out var cos);
            var turned = new List<Vector2Value>(vertices.Count);
            foreach (var vertex in vertices)
            {
                var x = mirror ? -vertex.X : vertex.X;
                var y = vertex.Y;
                turned.Add(new Vector2Value(x * cos - y * sin, x * sin + y * cos));
            }

            var triangles = new List<int>(indices.Count);
            for (var t = 0; t + 2 < indices.Count; t += 3)
            {
                triangles.Add(indices[t]);
                triangles.Add(mirror ? indices[t + 2] : indices[t + 1]);
                triangles.Add(mirror ? indices[t + 1] : indices[t + 2]);
            }

            return new AvatarSkinShape(id, turned, triangles);
        }
    }
}
