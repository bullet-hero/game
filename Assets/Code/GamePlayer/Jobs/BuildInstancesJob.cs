using System;
using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.Core.Models.Primitives;
using BH.Core.Models.States;
using BH.Core.Utils;
using BH.GamePlayer.Models;
using BH.GamePlayer.Models.Effects;
using BH.GamePlayer.Models.Groups;
using BH.GamePlayer.Utils;
using BH.SDK;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Enums.Text;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Rules;
using BH.Shared;
using BH.Shared.Collections;
using BH.Shared.Extensions;
using BH.Shared.Primitives;
using BH.SDK.Transforms;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using FrameUtils = BH.Shared.Utils.FrameUtils;

namespace BH.GamePlayer.Jobs
{
    // BH_USE_BURST is absent from Player Settings for DEBUGGING only; a shipped build has it ON, defined by
    // the `*_Release` Build Profile. Costs measured with it off are not release costs:
    // Docs/Architecture/BUILD_SPECIFICATIONS.md.

#if BH_USE_BURST
    [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast,
        OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
    public struct BuildInstancesJob : IJobParallelFor
    {
        [ReadOnly] public FrameData FrameData;
        [ReadOnly] public NativeReference<ThemeMatrix> FrameTheme;

        [ReadOnly] public uint Seed;
        [ReadOnly] public NativeHashMap<ObjectId, ObjectId> Id2ParentId;
        [ReadOnly] public RectInstancesGroup RectInstancesGroup;
        [ReadOnly] public ShapeInstancesGroup ShapeInstances;
        [ReadOnly] public EffectInstancesGroup EffectInstances;
        [ReadOnly] public TextInstancesGroup TextInstances;

        [ReadOnly] public bool CollidersOnly;
        [ReadOnly] public bool CollidersOnlyTransparent;
        [ReadOnly] public float4x4 CollidersOnlyColor;

        public NativeArray<ObjectType> FrameObjectTypes;
        public NativeArray<bool> LocalActiveMasks;
        public NativeArray<RectTransform2D> LocalTransforms;

        [NativeDisableParallelForRestriction] public NativeArray<ShapeId> ColliderIds;
        [NativeDisableParallelForRestriction] public NativeArray<int> MaterialIds;
        [NativeDisableParallelForRestriction] public NativeArray<int> MeshIds;
        [NativeDisableParallelForRestriction] public NativeArray<float4> ShapeUVs;
        [NativeDisableParallelForRestriction] public NativeArray<float4x4> ShapeColorMatrices;

        [NativeDisableParallelForRestriction] public NativeArray<EffectControlData> EffectData;
        [NativeDisableParallelForRestriction] public NativeArray<FixedBitArray64> EffectUpdateMasks;
        [NativeDisableParallelForRestriction] public NativeArray<EffectProperties> EffectProperties;
        [NativeDisableParallelForRestriction] public NativeArray<bool> EffectRenders;

        [NativeDisableParallelForRestriction] public NativeArray<ObjectId> TextObjectIds;
        [NativeDisableParallelForRestriction] public NativeArray<TextFrameData> FrameTextData;

        [NativeDisableParallelForRestriction] public NativeArray<int> ParentFrameIndexes;

        [ReadOnly] public NativeArray<ObjectId> Ids;
        [ReadOnly] public NativeHashMap<ObjectId, int> Id2Index;
        [ReadOnly] public NativeArray<int> Index2ShapeIndex;
        [ReadOnly] public NativeArray<int> Index2EffectIndex;
        [ReadOnly] public NativeArray<int> Index2TextIndex;

        public void Execute(int index)
        {
            // update parent
            var id = Ids[index];
            if (id == ObjectId.Null)
            {
                // for preserved objects
                ParentFrameIndexes[index] = FrameIndex.Invalid;
                return;
            }

            var pid = Id2ParentId[id];
            var parentIndex = Id2Index.TryGetValue(pid, out var pidIndex) ? pidIndex : FrameIndex.Invalid;
            ParentFrameIndexes[index] = parentIndex;

            // AN ORPHAN IS NOT A ROOT: a child whose parent is not in this frame is not drawn. Only
            // VISIBILITY goes: slot, collider and layer stay, as collision and hit-testing walk the same
            // index space.
            var orphaned = pid.IsNotNull() && parentIndex == FrameIndex.Invalid;

            // core
            var instance = RectInstancesGroup.Instances[id];
            var objectType = RectInstancesGroup.ObjectTypes[id];
            var visible = RectInstancesGroup.Actives[id] && !orphaned;
            var authoredLayer = RectInstancesGroup.Layers[id];
            var layer = authoredLayer * ValueRules.LayerCoefficient;

            // The EFFECTIVE layer (own plus every ancestor's), not the coefficient-scaled draw depth: nudging
            // LayerCoefficient must never reroll a level. Authored layers are whole numbers, so the sum is
            // too.
            var globalLayer = LayerMath.GetGlobalLayer(id, Id2ParentId, RectInstancesGroup.Layers);
            var src = RandomSource.ForObject(Seed, (int)math.round(globalLayer), instance.startFrame);

            var positionSlice = RectInstancesGroup.Positions.GetSlice(id);
            var rotationSlice = RectInstancesGroup.Rotations.GetSlice(id);
            var scaleSlice = RectInstancesGroup.Scales.GetSlice(id);
            var sizeSlice = RectInstancesGroup.Sizes.GetSlice(id);
            var anchorMinSlice = RectInstancesGroup.AnchorsMin.GetSlice(id);
            var anchorMaxSlice = RectInstancesGroup.AnchorsMax.GetSlice(id);
            var pivotSlice = RectInstancesGroup.Pivots.GetSlice(id);

            var position = FrameMath.GetGlobalFloat2(FrameData.Frame, FrameData.Time,
                ref instance, ref positionSlice, src, RandomTracks.Object_Position, defaults.position);
            var rotation = FrameMath.GetGlobalFloat(FrameData.Frame, FrameData.Time,
                ref instance, ref rotationSlice, src, RandomTracks.Object_Rotation, defaults.rotation);
            var scale = FrameMath.GetGlobalFloat2(FrameData.Frame, FrameData.Time,
                ref instance, ref scaleSlice, src, RandomTracks.Object_Scale, defaults.scale);
            var size = FrameMath.GetGlobalFloat2(FrameData.Frame, FrameData.Time,
                ref instance, ref sizeSlice, src, RandomTracks.Object_Size, defaults.size);
            var anchorMin = FrameMath.GetGlobalFloat2(FrameData.Frame, FrameData.Time,
                ref instance, ref anchorMinSlice, src, RandomTracks.Object_AnchorMin, defaults.anchor_min);
            var anchorMax = FrameMath.GetGlobalFloat2(FrameData.Frame, FrameData.Time,
                ref instance, ref anchorMaxSlice, src, RandomTracks.Object_AnchorMax, defaults.anchor_max);
            var pivot = FrameMath.GetGlobalFloat2(FrameData.Frame, FrameData.Time,
                ref instance, ref pivotSlice, src, RandomTracks.Object_Pivot, defaults.pivot);

            var transform = new RectTransform2D(position, layer, rotation, size, scale, anchorMin, anchorMax, pivot);

            FrameObjectTypes[index] = objectType;
            LocalTransforms[index] = transform;
            LocalActiveMasks[index] = visible;

            ref var themeThemeRef = ref FrameTheme.GetUnsafeReadOnlyRef();

            switch (objectType)
            {
                case ObjectType.ShapeObject:
                {
                    // Invalid means the texture index space was full this frame and this object was
                    // dropped from it (see BuildIdsJob) - nothing to write until the capacity grows.
                    var shapeIndex = Index2ShapeIndex[index];
                    if (shapeIndex == FrameIndex.Invalid) break;

                    var textureId = ShapeInstances.Textures[id];
                    var shapeId = ShapeInstances.Shapes[id];
                    var colliderId = ShapeInstances.Colliders[id];

                    var clrSlice = ShapeInstances.ColorStates.GetSlice(id);
                    var uvSlice = ShapeInstances.UVStates.GetSlice(id);
                    var defaultUV = GetDefaultUV(ShapeInstances, textureId);

                    ColliderIds[shapeIndex] = colliderId;

                    // Colliders Only draws the COLLIDER in one flat colour instead of the shape (see
                    // CollidersOnlyMath). Inframe objects - the avatar, the cursor - are exempt.
                    if (CollidersOnly && !id.IsInframe())
                    {
                        MaterialIds[shapeIndex] = CollidersOnlyMath.GetMaterialId(ShapeInstances, id,
                            CollidersOnlyTransparent);
                        MeshIds[shapeIndex] = CollidersOnlyMath.GetColliderMeshId(ShapeInstances, colliderId);
                        ShapeUVs[shapeIndex] = defaults.uv;
                        ShapeColorMatrices[shapeIndex] = CollidersOnlyColor;
                        break;
                    }

                    MaterialIds[shapeIndex] = GetMaterialId(ShapeInstances, id, textureId);

                    // Geometry comes from the SHAPE. Zero means "no mesh" (a Null or dangling ShapeId):
                    // invisible, not a substitute quad. The slot is still taken: collision walks this index
                    // space.
                    MeshIds[shapeIndex] = ShapeInstances.ShapeId2MeshId.TryGetValue(shapeId, out var meshId)
                        ? meshId
                        : 0;

                    ShapeUVs[shapeIndex] = FrameMath.GetGlobalUV(FrameData.Frame,
                        FrameData.Time, ref instance, ref uvSlice, src, RandomTracks.Object_ShapeUV, defaultUV);

                    ShapeColorMatrices[shapeIndex] = FrameMath.GetGlobalColor4X4(FrameData.Frame,
                        FrameData.Time, ref instance, ref clrSlice, src, RandomTracks.Object_ShapeColor,
                        ref themeThemeRef, defaults.color4x4);
                    break;
                }
                case ObjectType.EffectObject:
                {
                    var effectIndex = Index2EffectIndex[index];
                    if (effectIndex == FrameIndex.Invalid) break;

                    var effectInstance = EffectInstances.Instances[id];
                    // EffectId.Null or an unregistered id is valid, not missing data (the "empty is a
                    // fallback" convention): fall back to EffectState.Default instead of the missing-key
                    // indexer throwing.
                    if (!EffectInstances.States.TryGetValue(effectInstance.EffectId, out var effectState))
                        effectState = EffectState.Default;
                    var stateVersion = EffectInstances.GetStateVersion(effectInstance.EffectId);

                    // CLAMPED ON THE DEFAULT BRANCH (FrameUtils.ToLocalFrameClamped): an ANCHORED START draws
                    // before its authored start. The inframe branch is not clamped: a negative there is a
                    // defect, CheckedTime reports it.
                    var localTime = effectInstance.UseSpawnRealTime
                        ? FrameUtils.ToLocalTime(FrameData.TimeData.Time, effectInstance.SpawnRealTime) // for inframe
                        : FrameUtils.ClampTime(FrameUtils.ToLocalTime(FrameData.Time,
                            instance.startTime)); // for default
                    localTime = FrameUtils.CheckedTime(localTime);

                    EffectMath.GetEffect(ref effectState, src, ref themeThemeRef, out var properties);

                    // Properties first: the control data carries this frame's resolved lifetime and
                    // loop flag, which is what lets EffectTimeData bound a replay by how long a
                    // particle can live instead of by how far the playhead has travelled.
                    var data = new EffectControlData(localTime, effectState.config, src, stateVersion,
                        effectInstance.EffectId,
                        math.max(properties.Core_LifetimeBounds.x, properties.Core_LifetimeBounds.y),
                        properties.Core_Loop);

                    EffectData[effectIndex] = data;
                    EffectProperties[effectIndex] = properties;
                    EffectRenders[effectIndex] = properties.Core_Render;
                    EffectUpdateMasks[effectIndex] = effectInstance.UpdateMask;

                    break;
                }
                case ObjectType.TextObject:
                {
                    var textIndex = Index2TextIndex[index];
                    if (textIndex == FrameIndex.Invalid) break;

                    var textInstance = TextInstances.TextInstances[id];

                    var clrSlice = TextInstances.ClrStates.GetSlice(id);
                    var fontSizeSlice = TextInstances.FontSizeStates.GetSlice(id);
                    var fillmentSlice = TextInstances.FillmentStates.GetSlice(id);
                    var appearingSlice = TextInstances.AppearingStates.GetSlice(id);

                    var color = FrameMath.GetGlobalColor4(FrameData.Frame, FrameData.Time, ref instance,
                        ref clrSlice, src, RandomTracks.Object_TextColor, ref themeThemeRef, defaults.color);
                    var fontSize = FrameMath.GetGlobalFontSize(FrameData.Frame, FrameData.Time, ref instance,
                        ref fontSizeSlice, src, RandomTracks.Object_TextFontSize, TextRules.FontSize_Fallback,
                        out var autoFontSize);

                    // An empty track resolves to the fallback, and both fallbacks mean "effect off", so texts
                    // authored before these tracks existed render as before. The mode comes from the same
                    // call (it is on keys).
                    var fillment = FrameMath.GetGlobalTextEffect(FrameData.Frame, FrameData.Time, ref instance,
                        ref fillmentSlice, TextRules.Fillment_Fallback,
                        (byte)TextRules.FillDirection_Default, out var fillDirection);
                    var appearing = FrameMath.GetGlobalTextEffect(FrameData.Frame, FrameData.Time, ref instance,
                        ref appearingSlice, TextRules.Appearing_Fallback,
                        (byte)TextRules.AppearingMode_Default, out var appearingMode);

                    var frameData = new TextFrameData
                    {
                        Color = color,
                        FontResourceId = textInstance.FontResourceId,

                        AutoSize = autoFontSize,
                        FontSizeMin = fontSize.x,
                        FontSizeMax = fontSize.y,

                        WordWrap = textInstance.WordWrap,
                        HorizontalAlignment = textInstance.HorizontalAlignment,
                        VerticalAlignment = textInstance.VerticalAlignment,

                        Fillment = fillment,
                        Appearing = appearing,
                        FillDirection = (TextFillDirection)fillDirection,
                        AppearingMode = (TextAppearingMode)appearingMode,
                        Random = src,
                    };

                    FrameTextData[textIndex] = frameData;

                    // Only the owner, never the string: the text is managed (Core's TextsGroup) and
                    // TextsProvider copies it on the main thread when the slot changed hands or the author
                    // retyped it.
                    TextObjectIds[textIndex] = id;
                    break;
                }
                case ObjectType.RectObject:
                case ObjectType.PrefabObject:
                {
                    // Do nothing - a placement is a pure transform anchor, same as a bare RectObject.
                    break;
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }

        // Reads the SAME per-object verdict BuildIdsJob used for the index range, not one derived from the
        // index: a transparent material drawn from the opaque pool gets neither early-Z nor depth sorting.
        // Static so a test can pin it, like GetLayerZOffset in BuildInstancesParentingJob.

        /// <summary> Which batch material one shape draws with. Falls back to the transparent
        /// material whenever the opaque one is missing - that costs early-Z and nothing else,
        /// whereas an unregistered material id would not draw at all. </summary>
        public static int GetMaterialId(in ShapeInstancesGroup shapeInstances, ObjectId objectId,
            TextureResourceId textureId)
        {
            var opaque = shapeInstances.Shaders.TryGetValue(objectId, out var isOpaque) && isOpaque;
            if (opaque && shapeInstances.ResourceId2MaterialIdOpaque.TryGetValue(textureId, out var opaqueMaterialId))
                return opaqueMaterialId;
            if (shapeInstances.ResourceId2MaterialId.TryGetValue(textureId, out var materialId))
                return materialId;

            // The texture never registered (its file failed to load; RegistryManager keeps the level open).
            // The Null texture is always registered, so the object draws untextured instead of failing inside
            // a job.
            return shapeInstances.ResourceId2MaterialId.TryGetValue(TextureResourceId.Null, out var nullMaterialId)
                ? nullMaterialId
                : 0;
        }

        /// <summary> The texture's own UV rect, i.e. what an object with no UV track of its own
        /// draws. A texture that failed to load has none, and the full cell is what the Null texture
        /// carries anyway. </summary>
        public static float4 GetDefaultUV(in ShapeInstancesGroup shapeInstances, TextureResourceId textureId)
        {
            return shapeInstances.ResourceId2DefaultUV.TryGetValue(textureId, out var uv) ? uv : defaults.uv;
        }
    }
}