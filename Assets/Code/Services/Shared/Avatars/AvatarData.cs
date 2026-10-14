using System;
using System.Collections.Generic;
using BH.Core;
using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.Core.Models.Instances;
using BH.Core.Models.KeyStates;
using BH.Core.Models.States;
using BH.Core.Services;
using BH.Core.Services.Pools;
using BH.Core.Services.Registries;
using BH.Core.Utils;
using BH.SDK;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Values;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.SDK.Transforms;
using BH.Shared;
using BH.Shared.Extensions;
using BH.Shared.Primitives;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Services.Shared.Avatars
{
    public struct AvatarData
    {
        /// <summary> The heading, in radians, at which a skin stands upright: facing up. </summary>
        public const float BodyFacing = math.PI * 0.5f;

        [Header("Core")] public ObjectId ObjectId;
        public ObjectId BackgroundShadowId;
        public ObjectId BackgroundId;

        [Header("Effects")] public ObjectId MoveId;
        public ObjectId DashId;
        public ObjectId DamageId;
        public EffectId MoveEffectId;
        public EffectId DashEffectId;
        public EffectId DamageEffectId;

        // A fixed list, not an array: this struct is COPIED in and out of InframeAvatarService every frame.
        // Body and shadow are each a container plus MaxCellCount cells, whatever the skin uses; the
        // shadow tears off the SAME ranks (AVATAR_HUD_HISTORY.md).
        [Header("Body")] public FixedList512Bytes<ObjectId> BodyCellIds;
        public FixedList512Bytes<ObjectId> ShadowCellIds;

        [Header("Rings")] public FixedList512Bytes<ObjectId> HitboxSegmentIds;
        public ObjectId ShieldRingId;
        public ObjectId PingRingId;

        [Header("Eyes")] public ObjectId EyesContainerId;

        public ObjectId LeftEyeContainerId;
        public ObjectId LeftEyeId;
        public ObjectId LeftEyeTextId;

        public ObjectId RightEyeContainerId;
        public ObjectId RightEyeId;
        public ObjectId RightEyeTextId;

        [Header("Texts")] public ObjectId TextsContainerId;
        public ObjectId TextLeftTopId;
        public ObjectId TextRightTopId;
        public ObjectId TextLeftBottomId;
        public ObjectId TextRightBottomId;

        [Header("Hands")] public ObjectId HandsContainerId;
        public ObjectId LeftHandId;
        public ObjectId RightHandId;

        public void TakeIds(InframeObjectIdPool inframeObjectIdPool, InframeEffectIdPool inframeEffectIdPool)
        {
            ObjectId = inframeObjectIdPool.Get();
            BackgroundShadowId = inframeObjectIdPool.Get();
            BackgroundId = inframeObjectIdPool.Get();

            MoveId = inframeObjectIdPool.Get();
            DashId = inframeObjectIdPool.Get();
            DamageId = inframeObjectIdPool.Get();
            MoveEffectId = inframeEffectIdPool.Get();
            DashEffectId = inframeEffectIdPool.Get();
            DamageEffectId = inframeEffectIdPool.Get();

            BodyCellIds.Clear();
            ShadowCellIds.Clear();
            for (var i = 0; i < AvatarSkinRules.MaxCellCount; i++)
            {
                ShadowCellIds.Add(inframeObjectIdPool.Get());
                BodyCellIds.Add(inframeObjectIdPool.Get());
            }

            // Every segment is taken up front at MaxSegments: the count is decided after the avatar exists.
            HitboxSegmentIds.Clear();
            for (var i = 0; i < HitboxRingMath.MaxSegments; i++)
                HitboxSegmentIds.Add(inframeObjectIdPool.Get());
            ShieldRingId = inframeObjectIdPool.Get();
            PingRingId = inframeObjectIdPool.Get();

            EyesContainerId = inframeObjectIdPool.Get();

            LeftEyeContainerId = inframeObjectIdPool.Get();
            LeftEyeId = inframeObjectIdPool.Get();
            LeftEyeTextId = inframeObjectIdPool.Get();

            RightEyeContainerId = inframeObjectIdPool.Get();
            RightEyeId = inframeObjectIdPool.Get();
            RightEyeTextId = inframeObjectIdPool.Get();

            TextsContainerId = inframeObjectIdPool.Get();
            TextLeftTopId = inframeObjectIdPool.Get();
            TextRightTopId = inframeObjectIdPool.Get();
            TextLeftBottomId = inframeObjectIdPool.Get();
            TextRightBottomId = inframeObjectIdPool.Get();

            HandsContainerId = inframeObjectIdPool.Get();
            LeftHandId = inframeObjectIdPool.Get();
            RightHandId = inframeObjectIdPool.Get();
        }

        public void ReturnIds(InframeObjectIdPool inframeObjectIdPool, InframeEffectIdPool inframeEffectIdPool)
        {
            inframeObjectIdPool.Return(RightHandId);
            inframeObjectIdPool.Return(LeftHandId);
            inframeObjectIdPool.Return(HandsContainerId);

            inframeObjectIdPool.Return(TextRightBottomId);
            inframeObjectIdPool.Return(TextLeftBottomId);
            inframeObjectIdPool.Return(TextRightTopId);
            inframeObjectIdPool.Return(TextLeftTopId);
            inframeObjectIdPool.Return(TextsContainerId);

            inframeObjectIdPool.Return(RightEyeTextId);
            inframeObjectIdPool.Return(RightEyeId);
            inframeObjectIdPool.Return(RightEyeContainerId);

            inframeObjectIdPool.Return(LeftEyeTextId);
            inframeObjectIdPool.Return(LeftEyeId);
            inframeObjectIdPool.Return(LeftEyeContainerId);

            inframeObjectIdPool.Return(EyesContainerId);

            inframeObjectIdPool.Return(PingRingId);
            inframeObjectIdPool.Return(ShieldRingId);
            for (var i = HitboxSegmentIds.Length - 1; i >= 0; i--)
                inframeObjectIdPool.Return(HitboxSegmentIds[i]);
            HitboxSegmentIds.Clear();

            inframeEffectIdPool.Return(DamageEffectId);
            inframeEffectIdPool.Return(DashEffectId);
            inframeEffectIdPool.Return(MoveEffectId);
            inframeObjectIdPool.Return(DamageId);
            inframeObjectIdPool.Return(DashId);
            inframeObjectIdPool.Return(MoveId);

            for (var i = BodyCellIds.Length - 1; i >= 0; i--)
                inframeObjectIdPool.Return(BodyCellIds[i]);
            BodyCellIds.Clear();
            for (var i = ShadowCellIds.Length - 1; i >= 0; i--)
                inframeObjectIdPool.Return(ShadowCellIds[i]);
            ShadowCellIds.Clear();

            inframeObjectIdPool.Return(BackgroundId);
            inframeObjectIdPool.Return(BackgroundShadowId);
            inframeObjectIdPool.Return(ObjectId);
        }

        // What the scale curves were last WRITTEN with: a curve is baked into GPU memory on assignment, so it
        // is rewritten on change only. AVATAR_HUD_HISTORY.md
        private float2 _moveCurveScales;
        private float2 _dashCurveScales;

        // What the cells are painted with every frame; SetSkin is the only writer. The shapes themselves
        // live in LevelState (SetInframeShape), so only what SetCells reads per cell is kept here.
        private FixedList512Bytes<float4> _skinColors;
        private AvatarSkinElements _skinHidden;
        private float4 _skinDashBodyColor;
        private float4 _identityRing;
        private float _identityAlpha;
        private float4 _skinShadowColor;
        private FixedList128Bytes<byte> _cellParts;
        private FixedList512Bytes<AvatarCellLook> _cellLooks;
        private ShapeId _cellZeroShape;
        private int _columns;
        private int _rows;
        private int _filledCount;
        private float _bodySize;
        private bool _shapesCollapsed;

        // THE TEAR ORDER, BUILT ONCE PER SEED AND MASK. BuildRanks sorts up to MaxCellCount cells, nothing
        // once and pointless sixty times a second, so the seed it was built for is kept beside it.
        private FixedList128Bytes<byte> _cellRanks;
        private uint _cellRanksSeed;
        private bool _cellRanksBuilt;

        public void Add(AvatarInitData initData, LevelStateBuilder stateBuilder, TimeData timeData,
            ref LevelState levelState)
        {
            var textInstance = new TextInstance(FontResourceId.Default);
            var textFontSize = new FontSizeKeyState(50f);
            var eyesTextFontSize = new FontSizeKeyState(20f);

            stateBuilder.AddInframe(ObjectId, ObjectId.Null, true,
                initData.objectTransform, ref levelState);
            stateBuilder.AddInframe(BackgroundShadowId, ObjectId, true,
                initData.backgroundShadowTransform, ref levelState);
            for (var i = 0; i < ShadowCellIds.Length; i++)
                stateBuilder.AddInframeShape(ShadowCellIds[i], BackgroundShadowId, true,
                    ShapeId.Square.Fill, ShapeId.Null, RectTransform2D.Default, color.white, ref levelState);
            stateBuilder.AddInframe(BackgroundId, ObjectId, true,
                initData.backgroundTransform, ref levelState);
            for (var i = 0; i < BodyCellIds.Length; i++)
                stateBuilder.AddInframeShape(BodyCellIds[i], BackgroundId, true,
                    ShapeId.Square.Fill, ShapeId.Null, RectTransform2D.Default, color.white, ref levelState);

            // Render is deliberately absent from both masks: it is no longer a graph property, so
            // marking it dirty would push a bool nothing consumes. EffectsProvider.SyncRender reads
            // the flag straight off the frame's properties instead, every frame, for every effect.
            var effectDirtyMask1 = new FixedBitArray64();
            effectDirtyMask1.Set(EffectGameStatic.Index_StartVelocityMin, true);
            effectDirtyMask1.Set(EffectGameStatic.Index_StartVelocityMax, true);
            effectDirtyMask1.Set(EffectGameStatic.Index_ScaleCurveX, true);
            effectDirtyMask1.Set(EffectGameStatic.Index_ScaleCurveY, true);

            var effectDirtyMask2 = new FixedBitArray64();

            // The curve content is entirely derived, so it is built here rather than authored in
            // AvatarSettings.
            _moveCurveScales = DefaultCurveScales;
            _dashCurveScales = DefaultCurveScales;
            RegisterCurves(MoveEffectId, _moveCurveScales, ref levelState);
            RegisterCurves(DashEffectId, _dashCurveScales, ref levelState);
            RegisterCurves(DamageEffectId, DefaultCurveScales, ref levelState);

            stateBuilder.AddInframeEffect(MoveId, ObjectId, MoveEffectId, true, effectDirtyMask1,
                Idle(initData.moveEffectState, levelState.Curves, MoveEffectId), initData.moveEffectTransform, timeData,
                ref levelState);
            stateBuilder.AddInframeEffect(DashId, ObjectId, DashEffectId, true, effectDirtyMask1,
                Idle(initData.dashEffectState, levelState.Curves, DashEffectId), initData.dashEffectTransform, timeData,
                ref levelState);
            stateBuilder.AddInframeEffect(DamageId, ObjectId.Null, DamageEffectId, true, effectDirtyMask2,
                Idle(initData.damageEffectState, levelState.Curves, DamageEffectId), initData.damageEffectTransform,
                timeData, ref levelState);

            // Segments are DOTS, not dashes (no rotation needed); both rings are T16, thin enough to be a
            // line.
            for (var i = 0; i < HitboxSegmentIds.Length; i++)
                stateBuilder.AddInframeShape(HitboxSegmentIds[i], ObjectId, false,
                    ShapeId.Circle.Fill, ShapeId.Null, initData.hitboxRingTransform, color.white, ref levelState);
            stateBuilder.AddInframeShape(ShieldRingId, ObjectId, false,
                ShapeId.Circle.T16, ShapeId.Null, initData.shieldRingTransform, color.white, ref levelState);
            stateBuilder.AddInframeShape(PingRingId, ObjectId, false,
                ShapeId.Circle.T16, ShapeId.Null, initData.pingRingTransform, color.white, ref levelState);

            stateBuilder.AddInframe(EyesContainerId, ObjectId, true,
                initData.eyesContainerTransform, ref levelState);

            stateBuilder.AddInframe(LeftEyeContainerId, EyesContainerId, true,
                initData.leftEyeContainerTransform, ref levelState);
            stateBuilder.AddInframeShape(LeftEyeId, LeftEyeContainerId, true,
                ShapeId.Circle.Fill, ShapeId.Null, initData.leftEyeTransform, color.white, ref levelState);
            stateBuilder.AddInframeText(LeftEyeTextId, LeftEyeContainerId, true,
                textInstance, initData.leftEyeTextTransform, string.Empty, color.white, eyesTextFontSize,
                ref levelState);

            stateBuilder.AddInframe(RightEyeContainerId, EyesContainerId, true,
                initData.rightEyeContainerTransform, ref levelState);
            stateBuilder.AddInframeShape(RightEyeId, RightEyeContainerId, true,
                ShapeId.Circle.Fill, ShapeId.Null, initData.rightEyeTransform, color.white, ref levelState);
            stateBuilder.AddInframeText(RightEyeTextId, RightEyeContainerId, true,
                textInstance, initData.rightEyeTextTransform, string.Empty, color.white, eyesTextFontSize,
                ref levelState);

            stateBuilder.AddInframe(TextsContainerId, ObjectId, true,
                initData.textsContainerTransform, ref levelState);
            stateBuilder.AddInframeText(TextLeftTopId, TextsContainerId, true,
                textInstance, initData.textLeftTopTransform, string.Empty, color.white, textFontSize, ref levelState);
            stateBuilder.AddInframeText(TextRightTopId, TextsContainerId, true,
                textInstance, initData.textRightTopTransform, string.Empty, color.white, textFontSize, ref levelState);
            stateBuilder.AddInframeText(TextLeftBottomId, TextsContainerId, true,
                textInstance, initData.textLeftBottomTransform, string.Empty, color.white, textFontSize,
                ref levelState);
            stateBuilder.AddInframeText(TextRightBottomId, TextsContainerId, true,
                textInstance, initData.textRightBottomTransform, string.Empty, color.white, textFontSize,
                ref levelState);

            stateBuilder.AddInframe(HandsContainerId, ObjectId, true,
                initData.handsContainerTransform, ref levelState);
            stateBuilder.AddInframeShape(LeftHandId, HandsContainerId, true,
                ShapeId.Square.Fill, ShapeId.Null, initData.leftHandTransform, color.white, ref levelState);
            stateBuilder.AddInframeShape(RightHandId, HandsContainerId, true,
                ShapeId.Square.Fill, ShapeId.Null, initData.rightHandTransform, color.white, ref levelState);
        }

        public void Remove(LevelStateBuilder stateBuilder, ref LevelState levelState)
        {
            stateBuilder.RemoveInframeShape(RightHandId, ref levelState);
            stateBuilder.RemoveInframeShape(LeftHandId, ref levelState);
            stateBuilder.RemoveInframe(HandsContainerId, ref levelState);

            stateBuilder.RemoveInframeText(TextRightBottomId, ref levelState);
            stateBuilder.RemoveInframeText(TextLeftBottomId, ref levelState);
            stateBuilder.RemoveInframeText(TextRightTopId, ref levelState);
            stateBuilder.RemoveInframeText(TextLeftTopId, ref levelState);
            stateBuilder.RemoveInframe(TextsContainerId, ref levelState);

            stateBuilder.RemoveInframeText(RightEyeTextId, ref levelState);
            stateBuilder.RemoveInframeShape(RightEyeId, ref levelState);
            stateBuilder.RemoveInframe(RightEyeContainerId, ref levelState);

            stateBuilder.RemoveInframeText(LeftEyeTextId, ref levelState);
            stateBuilder.RemoveInframeShape(LeftEyeId, ref levelState);
            stateBuilder.RemoveInframe(LeftEyeContainerId, ref levelState);

            stateBuilder.RemoveInframe(EyesContainerId, ref levelState);

            stateBuilder.RemoveInframeShape(PingRingId, ref levelState);
            stateBuilder.RemoveInframeShape(ShieldRingId, ref levelState);
            for (var i = HitboxSegmentIds.Length - 1; i >= 0; i--)
                stateBuilder.RemoveInframeShape(HitboxSegmentIds[i], ref levelState);

            stateBuilder.RemoveInframeEffect(DamageId, DamageEffectId, ref levelState);
            stateBuilder.RemoveInframeEffect(DashId, DashEffectId, ref levelState);
            stateBuilder.RemoveInframeEffect(MoveId, MoveEffectId, ref levelState);

            for (var i = BodyCellIds.Length - 1; i >= 0; i--)
                stateBuilder.RemoveInframeShape(BodyCellIds[i], ref levelState);
            stateBuilder.RemoveInframe(BackgroundId, ref levelState);
            for (var i = ShadowCellIds.Length - 1; i >= 0; i--)
                stateBuilder.RemoveInframeShape(ShadowCellIds[i], ref levelState);
            stateBuilder.RemoveInframe(BackgroundShadowId, ref levelState);
            stateBuilder.RemoveInframe(ObjectId, ref levelState);
        }

        public void SetInitData(AvatarInitData data, ref LevelState levelState)
        {
            levelState.Instances.SetInframe(ObjectId, data.objectTransform);
            levelState.Instances.SetInframe(BackgroundShadowId, data.backgroundShadowTransform);
            levelState.Instances.SetInframe(BackgroundId, data.backgroundTransform);

            levelState.Instances.SetInframe(MoveId, data.moveEffectTransform);
            levelState.EffectInstances.SetState(MoveEffectId,
                Idle(data.moveEffectState, levelState.Curves, MoveEffectId));
            levelState.Instances.SetInframe(DashId, data.dashEffectTransform);
            levelState.EffectInstances.SetState(DashEffectId,
                Idle(data.dashEffectState, levelState.Curves, DashEffectId));
            levelState.Instances.SetInframe(DamageId, data.damageEffectTransform);
            levelState.EffectInstances.SetState(DamageEffectId,
                Idle(data.damageEffectState, levelState.Curves, DamageEffectId));

            for (var i = 0; i < HitboxSegmentIds.Length; i++)
                levelState.Instances.SetInframe(HitboxSegmentIds[i], data.hitboxRingTransform);
            levelState.Instances.SetInframe(ShieldRingId, data.shieldRingTransform);
            levelState.Instances.SetInframe(PingRingId, data.pingRingTransform);

            levelState.Instances.SetInframe(EyesContainerId, data.eyesContainerTransform);

            levelState.Instances.SetInframe(LeftEyeContainerId, data.leftEyeContainerTransform);
            levelState.Instances.SetInframe(LeftEyeId, data.leftEyeTransform);
            levelState.Instances.SetInframe(LeftEyeTextId, data.leftEyeTextTransform);

            levelState.Instances.SetInframe(RightEyeContainerId, data.rightEyeContainerTransform);
            levelState.Instances.SetInframe(RightEyeId, data.rightEyeTransform);
            levelState.Instances.SetInframe(RightEyeTextId, data.rightEyeTextTransform);

            levelState.Instances.SetInframe(TextsContainerId, data.textsContainerTransform);
            levelState.Instances.SetInframe(TextLeftTopId, data.textLeftTopTransform);
            levelState.Instances.SetInframe(TextRightTopId, data.textRightTopTransform);
            levelState.Instances.SetInframe(TextLeftBottomId, data.textLeftBottomTransform);
            levelState.Instances.SetInframe(TextRightBottomId, data.textRightBottomTransform);

            levelState.Instances.SetInframe(HandsContainerId, data.handsContainerTransform);
            levelState.Instances.SetInframe(LeftHandId, data.leftHandTransform);
            levelState.Instances.SetInframe(RightHandId, data.rightHandTransform);
        }

        public void SetSkin(in AvatarSkinState skin, ShapeMeshRegistry meshes, ref LevelState levelState)
        {
            var colorEyesState = Color4X4KeyState.GetDefault(skin.colorEyes);
            var colorHandsState = Color4X4KeyState.GetDefault(skin.colorHands);

            _skinDashBodyColor = skin.GetDashBody();
            _skinShadowColor = skin.colorShadow;
            _skinColors = skin.colors;
            if (_skinColors.Length == 0) _skinColors.Add(skin.colorBackground);
            _skinHidden = AvatarSkinElements.All & ~skin.elements;

            _columns = math.max(1, (int)skin.columns);
            _rows = math.max(1, (int)skin.rows);
            _bodySize = skin.size > 0f ? skin.size : 1f;
            _cellParts = skin.cellParts;
            _filledCount = skin.FilledCount;

            // A custom shape is mapped into this LevelState here; a built-in one already is, and AddShape
            // only rewrites its entry. Its mesh was registered by AvatarSkinService first.
            _cellLooks.Clear();
            for (var i = 0; i < skin.parts.Length && _cellLooks.Length < _cellLooks.Capacity; i++)
            {
                var part = skin.parts[i];
                levelState.ShapeInstances.AddShape(part.shape, meshes);
                _cellLooks.Add(new AvatarCellLook
                {
                    rotation = (half)math.radians(part.rotation),
                    scale = (half)part.scale,
                    color = part.color,
                    mirror = part.mirror,
                });
            }

            // The shapes live in LevelState from here on; only cell 0's is kept, for leaving the collapse.
            for (var i = 0; i < BodyCellIds.Length; i++)
            {
                var cell = i < _cellParts.Length ? _cellParts[i] : (byte)0;
                var shape = cell != 0 && cell - 1 < skin.parts.Length ? skin.parts[cell - 1].shape : ShapeId.Square.Fill;
                if (i == 0) _cellZeroShape = shape;
                levelState.ShapeInstances.SetInframeShape(BodyCellIds[i], shape);
                levelState.ShapeInstances.SetInframeShape(ShadowCellIds[i], shape);
            }

            _shapesCollapsed = false;
            _cellRanksBuilt = false;


            levelState.ShapeInstances.ColorStates.SetElement(LeftEyeId, 0, colorEyesState);
            levelState.ShapeInstances.ColorStates.SetElement(RightEyeId, 0, colorEyesState);

            levelState.ShapeInstances.ColorStates.SetElement(LeftHandId, 0, colorHandsState);
            levelState.ShapeInstances.ColorStates.SetElement(RightHandId, 0, colorHandsState);


            var moveState = levelState.EffectInstances.States[MoveEffectId];
            var dashState = levelState.EffectInstances.States[DashEffectId];
            var damageState = levelState.EffectInstances.States[DamageEffectId];

            moveState.core.textureResourceId = skin.backgroundTextureId;
            dashState.core.textureResourceId = skin.backgroundTextureId;
            damageState.core.textureResourceId = skin.backgroundTextureId;
            levelState.Curves.SetColorGradient(MoveEffectId, BuildEffectGradient(skin.colorMoveEffect));
            levelState.Curves.SetColorGradient(DashEffectId, BuildEffectGradient(skin.colorDashEffect));
            levelState.Curves.SetColorGradient(DamageEffectId, BuildEffectGradient(skin.colorDamageEffect));

            moveState.curvesHash = levelState.Curves.GetContentHash(MoveEffectId);
            dashState.curvesHash = levelState.Curves.GetContentHash(DashEffectId);
            damageState.curvesHash = levelState.Curves.GetContentHash(DamageEffectId);

            levelState.EffectInstances.SetState(MoveEffectId, moveState);
            levelState.EffectInstances.SetState(DashEffectId, dashState);
            levelState.EffectInstances.SetState(DamageEffectId, damageState);
        }

        public void SetRun(AvatarRunData runData, ref LevelState levelState)
        {
            // Show mask (a & b) == b
            var showBackground = (runData.showMask & AvatarShowMask.Background) == AvatarShowMask.Background;
            // A skin can leave a part out; the screen's mask can only take more away.
            var showEyes = (runData.showMask & AvatarShowMask.Eyes) == AvatarShowMask.Eyes &&
                           HasElement(AvatarSkinElements.Eyes);
            var showEyeTexts = (runData.showMask & AvatarShowMask.EyeTexts) == AvatarShowMask.EyeTexts;
            var showHands = (runData.showMask & AvatarShowMask.Hands) == AvatarShowMask.Hands &&
                            HasElement(AvatarSkinElements.Hands);
            var showCornerTexts = (runData.showMask & AvatarShowMask.CornerTexts) == AvatarShowMask.CornerTexts;
            var showShadows = (runData.showMask & AvatarShowMask.Shadows) == AvatarShowMask.Shadows &&
                              HasElement(AvatarSkinElements.Shadow);
            var showHitboxRing = (runData.showMask & AvatarShowMask.HitboxRing) == AvatarShowMask.HitboxRing;
            var showShieldRing = (runData.showMask & AvatarShowMask.ShieldRing) == AvatarShowMask.ShieldRing;
            var showPingRing = (runData.showMask & AvatarShowMask.PingRing) == AvatarShowMask.PingRing;

            levelState.Instances.Actives[BackgroundId] = showBackground;
            levelState.Instances.Actives[BackgroundShadowId] = showShadows;
            levelState.Instances.Actives[EyesContainerId] = showEyes;

            levelState.Instances.Actives[LeftEyeTextId] = showEyeTexts;
            levelState.Instances.Actives[RightEyeTextId] = showEyeTexts;

            levelState.Instances.Actives[HandsContainerId] = showHands;
            levelState.Instances.Actives[TextsContainerId] = showCornerTexts;

            // THE COUNT IS THE SWITCH, not only the mask: a screen that never fills it in draws no
            // ring at all, which is what an avatar with nothing to say about lives wants, and the
            // mask stays what it is - a per-avatar override rather than the only way to be silent.
            SetHitboxRing(runData, showHitboxRing, ref levelState);
            SetSweepRing(ShieldRingId, showShieldRing && runData.renderShieldRing,
                runData.shieldRingRadius, runData.shieldRingColor, ref levelState);
            SetSweepRing(PingRingId, showPingRing && runData.renderPingRing,
                runData.pingRingRadius, runData.pingRingColor, ref levelState);

            // Core
            levelState.Instances.Positions[ObjectId, 0] = new Float2KeyState(runData.avatarPosition);
            levelState.Instances.Scales[ObjectId, 0] = new Float2KeyState(runData.avatarScale);

            // The heading is 0 facing right; a skin's up is its front, so the body turns a quarter less.
            levelState.Instances.Rotations[BackgroundId, 0] = new FloatKeyState(runData.avatarAngle - BodyFacing);

            // The skin's size scales the drawn body and shadow only; the collider is derived from avatarScale.
            var size = _bodySize > 0f ? _bodySize : 1f;
            // The body is turned by BodyFacing, so its own up is the heading: the squish stretches along y.
            var scale = size * new float2(1f - runData.backgroundSquish, 1f + runData.backgroundSquish);
            levelState.Instances.Scales[BackgroundId, 0] = new Float2KeyState(scale);

            if (_shapesCollapsed == runData.shatterEffect) CollapseShapes(!runData.shatterEffect, ref levelState);
            RefreshRanks(runData.shatterSeed);

            // The dash tint colours the BODY only: a shadow is a shadow whatever casts it.
            var dashTint = HasElement(AvatarSkinElements.DashBody) ? math.saturate(runData.dashTint) : 0f;
            SetCells(BodyCellIds, runData, dashTint, showBackground, true, ref levelState);
            SetCells(ShadowCellIds, runData, -1f, showShadows, false, ref levelState);

            levelState.Instances.Positions[BackgroundShadowId, 0] = new Float2KeyState(runData.backgroundShadowOffset);
            levelState.Instances.Rotations[BackgroundShadowId, 0] = new FloatKeyState(runData.avatarAngle - BodyFacing);
            levelState.Instances.Scales[BackgroundShadowId, 0] = new Float2KeyState(scale);

            // Effects
            levelState.Instances.Positions[DamageId, 0] = new Float2KeyState(runData.damageEffectPosition);

            var moveState = levelState.EffectInstances.States[MoveEffectId];
            var dashState = levelState.EffectInstances.States[DashEffectId];
            var damageState = levelState.EffectInstances.States[DamageEffectId];

            moveState.core.render = runData.renderMoveEffect && HasElement(AvatarSkinElements.MoveEffect);
            dashState.core.render = runData.renderDashEffect && HasElement(AvatarSkinElements.DashEffect);
            damageState.core.render = runData.renderDamageEffect && HasElement(AvatarSkinElements.DamageEffect);
            moveState.forces.startVelocityMin = new Vector2State(runData.moveEffectStartVelocityMin);
            moveState.forces.startVelocityMax = new Vector2State(runData.moveEffectStartVelocityMax);
            dashState.forces.startVelocityMin = new Vector2State(runData.dashEffectStartVelocityMin);
            dashState.forces.startVelocityMax = new Vector2State(runData.dashEffectStartVelocityMax);

            var moveScales = runData.moveEffectScales * runData.avatarScale;
            var dashScales = runData.dashEffectScales * runData.avatarScale;

            // Per-frame path on purpose: a state version bump would replay the graph from zero every frame.
            levelState.EffectInstances.SetStatePerFrame(MoveEffectId, moveState);
            levelState.EffectInstances.SetStatePerFrame(DashEffectId, dashState);
            levelState.EffectInstances.SetStatePerFrame(DamageEffectId, damageState);

            // After the per-frame writes on purpose: this one moves the version, so it must not be
            // undone by a SetStatePerFrame landing on top of it with a stale hash.
            SyncScaleCurves(MoveEffectId, moveScales, ref _moveCurveScales, ref levelState);
            SyncScaleCurves(DashEffectId, dashScales, ref _dashCurveScales, ref levelState);

            // Eyes
            levelState.Instances.Positions[EyesContainerId, 0] = new Float2KeyState(runData.eyesPosition);
            levelState.Instances.Rotations[EyesContainerId, 0] = new FloatKeyState(runData.eyesAngle);
            levelState.Instances.Scales[EyesContainerId, 0] = new Float2KeyState(runData.eyesScale);

            levelState.Texts.SetText(LeftEyeTextId, runData.leftEyeText);
            levelState.Texts.SetText(RightEyeTextId, runData.rightEyeText);

            levelState.Instances.Scales[LeftEyeId, 0] = new Float2KeyState(runData.leftEyeScale);
            levelState.Instances.Positions[LeftEyeId, 0] = new Float2KeyState(runData.leftEyePosition);
            levelState.Instances.Scales[RightEyeId, 0] = new Float2KeyState(runData.rightEyeScale);
            levelState.Instances.Positions[RightEyeId, 0] = new Float2KeyState(runData.rightEyePosition);

            // The pupil fades with its eye (a child of the eye CONTAINER, so it does not squash).
            SetEyeTextAlpha(LeftEyeTextId, runData.leftEyeScale.y, ref levelState);
            SetEyeTextAlpha(RightEyeTextId, runData.rightEyeScale.y, ref levelState);

            // Hands
            levelState.Instances.Rotations[HandsContainerId, 0] = new FloatKeyState(runData.handsAngle);

            levelState.Instances.Positions[LeftHandId, 0] = new Float2KeyState(runData.leftHandPosition);
            levelState.Instances.Rotations[LeftHandId, 0] = new FloatKeyState(runData.leftHandAngle);
            var leftHandScale = runData.leftHandScale + new float2(runData.leftHandSquish, -runData.leftHandSquish);
            levelState.Instances.Scales[LeftHandId, 0] = new Float2KeyState(leftHandScale);

            levelState.Instances.Positions[RightHandId, 0] = new Float2KeyState(runData.rightHandPosition);
            levelState.Instances.Rotations[RightHandId, 0] = new FloatKeyState(runData.rightHandAngle);
            var rightHandScale = runData.rightHandScale + new float2(runData.rightHandSquish, -runData.rightHandSquish);
            levelState.Instances.Scales[RightHandId, 0] = new Float2KeyState(rightHandScale);

            // Texts
            levelState.Instances.Positions[TextsContainerId, 0] = new Float2KeyState(runData.textsPosition);
            levelState.Instances.Rotations[TextsContainerId, 0] = new FloatKeyState(runData.textsAngle);
            levelState.Instances.Scales[TextsContainerId, 0] = new Float2KeyState(runData.textsScale);

            levelState.Texts.SetText(TextLeftTopId, runData.textLeftTop);
            levelState.Texts.SetText(TextRightTopId, runData.textRightTop);
            levelState.Texts.SetText(TextLeftBottomId, runData.textLeftBottom);
            levelState.Texts.SetText(TextRightBottomId, runData.textRightBottom);
        }

        // Two ways to draw a body (GraphicsSettings.Avatar.Render): a grid with wholeness taking cells out,
        // or ONE square with wholeness as transparency. The ranks are built here, not by the controller. The
        // shadow tears, the body ghosts its lost cells; an empty cell is never drawn. AVATAR_HUD_HISTORY.md

        private void RefreshRanks(uint seed)
        {
            if (_cellRanksBuilt && _cellRanksSeed == seed) return;
            _cellRanks = ShatterGridMath.BuildRanks(seed, _columns, _rows, _cellParts);
            _cellRanksSeed = seed;
            _cellRanksBuilt = true;
        }

        // Collapsed, cell 0 draws the one square; it is the only cell the collapse touches.

        private void CollapseShapes(bool collapsed, ref LevelState levelState)
        {
            _shapesCollapsed = collapsed;
            if (BodyCellIds.Length == 0) return;

            var shape = collapsed ? ShapeId.Square.Fill : _cellZeroShape;
            levelState.ShapeInstances.SetInframeShape(BodyCellIds[0], shape);
            levelState.ShapeInstances.SetInframeShape(ShadowCellIds[0], shape);
        }

        // A negative dashTint paints the shadow colour; otherwise each cell's own colour, tinted to the dash body.

        private void SetCells(FixedList512Bytes<ObjectId> cellIds, AvatarRunData runData, float dashTint,
            bool show, bool ghosts, ref LevelState levelState)
        {
            var wholeness = math.saturate(runData.wholeness);
            var cellCount = _columns * _rows;

            if (!runData.shatterEffect)
            {
                var color = CellColor(0, dashTint, true);
                var alpha = color.w * math.lerp(ShatterGridMath.FadedAlpha, 1f, wholeness);
                var faded = new float4(color.x, color.y, color.z, alpha);

                for (var i = 0; i < cellIds.Length; i++)
                {
                    var solo = i == 0;
                    levelState.Instances.Actives[cellIds[i]] = show && solo;
                    if (!solo) continue;

                    levelState.Instances.Positions[cellIds[i], 0] = new Float2KeyState(float2.zero);
                    levelState.Instances.Rotations[cellIds[i], 0] = new FloatKeyState(0f);
                    levelState.Instances.Scales[cellIds[i], 0] = new Float2KeyState(new float2(1f));
                    levelState.ShapeInstances.ColorStates.SetElement(cellIds[i], 0,
                        Color4X4KeyState.GetDefault(faded));
                }

                return;
            }

            // A CELL AT ALPHA 0 IS TURNED OFF RATHER THAN DRAWN TRANSPARENT: a fully faded cell still costs a
            // draw. A ghosted grid never reaches alpha 0, so its filled cells are always drawn.
            for (var i = 0; i < cellIds.Length; i++)
            {
                var filled = i < cellCount && i < _cellParts.Length && _cellParts[i] != 0;
                var lit = filled ? ShatterGridMath.CellAlpha(_cellRanks[i], wholeness, _filledCount) : 0f;
                var alive = show && filled && (ghosts || lit > 0f);
                levelState.Instances.Actives[cellIds[i]] = alive;
                if (!alive) continue;

                var color = CellColor(i, dashTint, false);
                var cellColor = ghosts
                    ? ShatterGridMath.GhostedCellColor(color, lit)
                    : new float4(color.x, color.y, color.z, color.w * lit);

                var look = CellLook(i);
                var cellSize = ShatterGridMath.CellSizeFor(cellColor.w, _columns, _rows) * (float)look.scale;
                if (look.mirror) cellSize.x = -cellSize.x;

                levelState.Instances.Positions[cellIds[i], 0] =
                    new Float2KeyState(ShatterGridMath.CellPosition(i, _columns, _rows));
                levelState.Instances.Rotations[cellIds[i], 0] = new FloatKeyState((float)look.rotation);
                levelState.Instances.Scales[cellIds[i], 0] = new Float2KeyState(cellSize);
                levelState.ShapeInstances.ColorStates.SetElement(cellIds[i], 0,
                    Color4X4KeyState.GetDefault(cellColor));
            }
        }

        // Hidden, not shown: zero before the first SetSkin draws every part.
        private bool HasElement(AvatarSkinElements element) => (_skinHidden & element) == 0;

        private AvatarCellLook CellLook(int cell)
        {
            if (cell < _cellParts.Length && _cellParts[cell] != 0 && _cellParts[cell] - 1 < _cellLooks.Length)
                return _cellLooks[_cellParts[cell] - 1];
            return new AvatarCellLook { scale = (half)1f };
        }

        /// <summary> Marks this avatar as someone else's in a room (AvatarIdentity): its lit ring takes
        /// <paramref name="ring"/> and its body draws at <paramref name="alpha"/>. A zero ring and an alpha of 1
        /// are the player's own avatar. </summary>
        public void SetIdentity(float4 ring, float alpha)
        {
            _identityRing = ring;
            _identityAlpha = math.saturate(alpha);
        }

        // Zero means "never set": a fresh struct is the player's own avatar, solid with a white ring.
        private float IdentityAlpha => _identityAlpha > 0f ? _identityAlpha : 1f;

        private float4 CellColor(int cell, float dashTint, bool firstColor)
        {
            if (dashTint < 0f) return _skinShadowColor * new float4(1f, 1f, 1f, IdentityAlpha);

            var color = firstColor ? 0 : CellLook(cell).color;
            var index = math.clamp(color, 0, math.max(0, _skinColors.Length - 1));
            var body = _skinColors.Length > 0 ? _skinColors[index] : AvatarSkinState.Default.colorBackground;
            return math.lerp(body, _skinDashBodyColor, dashTint) * new float4(1f, 1f, 1f, IdentityAlpha);
        }

        // Active is the only way a segment hides; a spent one is drawn dim (a holed ring loses the hitbox
        // reading).

        private void SetHitboxRing(AvatarRunData runData, bool show, ref LevelState levelState)
        {
            var count = math.clamp(runData.hitboxSegmentCount, 0, HitboxSegmentIds.Length);
            var lit = math.clamp(runData.hitboxLitCount, 0, count);
            var scale = new float2(runData.hitboxSegmentSize);

            for (var i = 0; i < HitboxSegmentIds.Length; i++)
            {
                var segmentId = HitboxSegmentIds[i];
                var active = show && i < count;
                levelState.Instances.Actives[segmentId] = active;
                if (!active) continue;

                levelState.Instances.Positions[segmentId, 0] =
                    new Float2KeyState(HitboxRingMath.SegmentPosition(i, count));
                levelState.Instances.Scales[segmentId, 0] = new Float2KeyState(scale);
                levelState.ShapeInstances.ColorStates.SetElement(segmentId, 0,
                    Color4X4KeyState.GetDefault(i < lit ? LitRing(runData.hitboxLitColor) : runData.hitboxDimColor));
            }
        }

        private float4 LitRing(float4 lit) =>
            _identityRing.w > 0f ? new float4(_identityRing.xyz, lit.w) : lit;

        // A RING IS SIZED BY SCALE RATHER THAN BY SIZE, because the shape's own geometry is baked to
        // a 1x1 box: scaling it is what moves the rim, and it keeps the stroke proportional to the
        // radius the way a contracting shield reads best - the line thins as it closes in.

        private static void SetSweepRing(ObjectId ringId, bool show, float radius, float4 color,
            ref LevelState levelState)
        {
            levelState.Instances.Actives[ringId] = show;
            if (!show) return;

            levelState.Instances.Scales[ringId, 0] = new Float2KeyState(new float2(radius * 2f));
            levelState.ShapeInstances.ColorStates.SetElement(ringId, 0, Color4X4KeyState.GetDefault(color));
        }

        // WHITE RATHER THAN THE COLOUR IT HAS, and that is a limit rather than a choice: an eye text
        // is added white and no skin field paints it, so there is nothing to preserve yet. The day
        // one does, this reads its RGB instead of assuming it.

        private static void SetEyeTextAlpha(ObjectId textId, float alpha, ref LevelState levelState)
            => levelState.TextInstances.ClrStates.SetElement(textId, 0,
                Color4KeyState.GetValue(new float4(1f, 1f, 1f, math.saturate(alpha))));

        // core.render is owned by AvatarRunData (SetRun is its only writer) and core.particleShapeId loads as
        // Null ("draw no particles"): both are fixed up here on spawn. AVATAR_HUD_HISTORY.md

        /// <summary> Effect state as spawned: authored config, emission off, the default particle
        /// shape, curve hash matching whatever this avatar registered for that effect. </summary>
        private static EffectState Idle(EffectState state, CurvesGroup curves, EffectId effectId)
        {
            state.core.render = false;
            state.core.particleShapeId = EffectRules.Core.ParticleShapeId_Default;
            state.curvesHash = curves.GetContentHash(effectId);
            return state;
        }

        // Avatar curve content

        /// <summary> Scale curve endpoints an effect starts with, matching what AvatarSettings used
        /// to carry: three times size at birth, one at death. SetRun replaces them as soon as it
        /// knows the avatar's real scale. </summary>
        private static readonly float2 DefaultCurveScales = new(3f, 1f);

        private static void RegisterCurves(EffectId effectId, float2 scales, ref LevelState levelState)
            => levelState.Curves.Set(effectId, BuildScaleCurve(scales), BuildScaleCurve(scales),
                null, BuildEffectGradient(new float4(1f, 1f, 1f, 1f)));

        private void SyncScaleCurves(EffectId effectId, float2 scales, ref float2 written,
            ref LevelState levelState)
        {
            if (scales.Equals(written)) return;
            written = scales;

            // Both axes get their own CurveValue rather than one shared instance: the group
            // converts each into its own AnimationCurve, and sharing would only save an allocation
            // on a path that runs when the avatar's scale changes.
            levelState.Curves.SetScaleCurves(effectId, BuildScaleCurve(scales), BuildScaleCurve(scales));

            var state = levelState.EffectInstances.States[effectId];
            state.curvesHash = levelState.Curves.GetContentHash(effectId);
            levelState.EffectInstances.SetState(effectId, state);
        }

        /// <summary> A particle's size over its life: from x at birth to y at death. </summary>
        private static CurveValue BuildScaleCurve(float2 scales) => new(new List<CurveKeyframeValue>
        {
            new(0f, scales.x),
            new(1f, scales.y),
        }, CurveWrapMode.Default, CurveWrapMode.Default);

        // The alpha envelope is fixed (full until half-life, then out) and the colour is the skin's,
        // which is exactly what AvatarSettings stored - so the whole gradient is derivable and none
        // of it needs authoring.

        /// <summary> The avatar's particle ramp: one colour stop from the skin, a fixed fade. </summary>
        private static GradientValue BuildEffectGradient(float4 color) => new(
            new List<GradientColorKeyValue> { new(new Color4Value(color.x, color.y, color.z, color.w), 0f) },
            new List<GradientAlphaKeyValue>
            {
                new(1f, 0f),
                new(1f, 0.5f),
                new(0f, 1f),
            },
            GradientInterpolationMode.Blend, GradientColorSpace.Linear);
    }
}