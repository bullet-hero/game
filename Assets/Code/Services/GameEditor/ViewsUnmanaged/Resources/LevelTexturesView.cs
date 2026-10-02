using BH.Services.Shared.Storage;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using BH.Core.Services;
using BH.Core.Utils;
using BH.GameEditor;
using BH.GameEditor.Services;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Models.Resources;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.SDK.Utils;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.Shared;
using BH.Services.Shared.Progress;
using BH.Shared.Localization;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged.Resources
{
    public class LevelTexturesView : BaseLevelResourceView<TextureResourceId>
    {
        // How much of an image file is read to answer "how big is it, and can it be transparent".
        // ImageHeaderReader needs 33 bytes for a PNG and walks a JPEG's segments, which are a few
        // hundred at most - this is generous rather than tuned, and it is read at most once per
        // expanded row.
        private const int HeaderProbeBytes = 8 * 1024;

        private readonly RegistryManager _registryManager;
        private readonly ILocalizedText _text;

        // The dropdown choices, rebuilt once per Refresh rather than held for the view's lifetime: a
        // row is a pooled element, so there is no per-row object to hang a LocalizedEnumDropdown off,
        // and rebuilding a dozen strings per refresh is what makes the list follow a language change
        // for free.
        private readonly List<string> _kindChoices = new();
        private readonly List<string> _alphaChoices = new();
        private readonly List<string> _samplingChoices = new();
        private readonly List<string> _compressionChoices = new();
        private readonly List<string> _wrapChoices = new();

        // WHICH ROWS ARE EXPANDED IS HELD BY RESOURCE, NEVER BY ELEMENT. A ListView recycles its
        // elements, so a Foldout's own value belongs to whichever row that element is currently
        // showing - leave it alone across a bind and a row scrolled away arrives back expanded on top
        // of a different resource, showing that one's fields under the previous one's numbers. This
        // set is the same "hold state by id, re-resolve on read" rule the inspector already follows,
        // and every bind writes the foldout from it explicitly.
        private readonly HashSet<TextureResourceId> _expanded = new();

        private static readonly TextureKind[] KindOrder =
        {
            TextureKind.Auto, TextureKind.Photo, TextureKind.Graphic, TextureKind.PixelArt,
            TextureKind.Gradient,
        };

        private static readonly TextureAlpha[] AlphaOrder =
        {
            TextureAlpha.Auto, TextureAlpha.Opaque,
        };

        private static readonly TextureSampling[] SamplingOrder =
        {
            TextureSampling.Auto, TextureSampling.Smooth, TextureSampling.Sharp,
        };

        private static readonly TextureCompressionKind[] CompressionOrder =
        {
            TextureCompressionKind.Auto, TextureCompressionKind.Allow, TextureCompressionKind.Refuse,
        };

        // ONE choices list serves both wrap dropdowns: the two axes take the same three values, and
        // the list is read positionally against this one order by either of them.
        private static readonly TextureWrapKind[] WrapOrder =
        {
            TextureWrapKind.Clamp, TextureWrapKind.Repeat, TextureWrapKind.Mirror,
        };

        // Level.Resources.Textures is a Dictionary<TextureResourceId,TextureResource> (unordered,
        // not IList) - ListView needs an IList itemsSource, so this is a snapshot rebuilt in
        // GetResources() (called once per Refresh, before RefreshItems triggers per-row binds) and
        // read positionally by GetResourceIdAt/GetResourceUriAt - same approach as LevelThemesView.
        private readonly List<TextureResource> _resources = new();

        public LevelTexturesView(GameData gameData, LevelResourcesService resourcesService,
            FileSystemService fileSystem, EditorSettings editorSettings, RegistryManager registryManager,
            ResourceMetaEditorView metaEditor, LevelEditor levelEditor, OperationPool operationPool,
            BusyGateService busy, ResourceDeleteConfirmView deleteConfirm, ILocalizedText text,
            VisualElement root)
            : base(gameData, resourcesService, fileSystem, editorSettings,
                metaEditor, levelEditor, operationPool, busy, deleteConfirm, text,
                "resources-textures-list", "resources-textures-uri-type", "resources-textures-uri",
                "resources-textures-browse", "resources-textures-add", root)
        {
            _registryManager = registryManager;
            _text = text;
        }

        protected override ResourceType MetaResourceType => ResourceType.Texture;

        protected override string BrowseTitle => Text.Get("editor_resources_browse_texture");
        protected override string BrowseExtensions => "png,jpg,jpeg";

        protected override IList GetResources()
        {
            _resources.Clear();
            _resources.AddRange(GameData.Level.Resources.Textures.Values);

            Fill(_kindChoices, KindOrder);
            Fill(_alphaChoices, AlphaOrder);
            Fill(_samplingChoices, SamplingOrder);
            Fill(_compressionChoices, CompressionOrder);
            Fill(_wrapChoices, WrapOrder);

            // A resource that is gone must not keep a row expanded when its id is reused - and an id
            // IS reused, since NextUserResourceId fills the first free negative slot.
            _expanded.RemoveWhere(id => !GameData.Level.Resources.Textures.ContainsKey(id));

            return _resources;
        }

        protected override TextureResourceId GetResourceIdAt(int index) => _resources[index].TextureResourceId;

        protected override string GetResourceUriAt(int index)
        {
            var sources = _resources[index].Sources;
            return sources.Count > 0 ? sources[0].Uri : string.Empty;
        }

        protected override UniTask<bool> Add(ResourceUriType uriType, string uri, CancellationToken token)
            => ResourcesService.AddTexture(uriType, uri, token);


        // The level walked whole, templates included - see the SDK's ResourceReferenceUtils.
        protected override int CountReferences(TextureResourceId resourceId)
            => ResourceReferenceUtils.CountTextureReferences(GameData.Level, resourceId);

        protected override void Remove(TextureResourceId resourceId) => ResourcesService.RemoveTexture(resourceId);

        protected override UniTask Reimport(TextureResourceId resourceId) =>
            ResourcesService.ReimportTexture(resourceId);

        protected override void BindPreview(VisualElement element, ItemState state, TextureResourceId resourceId)
        {
            var image = element.Q<Image>("preview-texture");
            if (_registryManager.Textures.Indexes.TryGetValue(resourceId, out var entry))
            {
                image.image = entry.Texture;
                image.style.display = DisplayStyle.Flex;
            }
            else
            {
                image.image = null;
                image.style.display = DisplayStyle.None;
            }

            BindKind(element, resourceId);
            BindDetails(element, resourceId);
        }

        protected override void UnbindPreview(VisualElement element, ItemState state)
        {
            // Called for EVERY pooled element when the panel hides, including ones that were never
            // bound - so nothing here may assume a resource. Clearing the report is what stops a
            // recycled row from showing the previous resource's numbers for the frame between a bind
            // and the read that replaces them.
            var report = element.Q<Label>("texture-report");
            if (report != null) report.text = string.Empty;

            base.UnbindPreview(element, state);
        }

        // The six authored fields an image carries, and the only editor surface for them. They sit
        // on the ROW rather than in an inspector because they belong to the resource itself, exactly
        // like the reimport and metadata buttons beside them.
        //
        // Kind stays on the collapsed row and the other five are behind the foldout, which is a
        // judgement about frequency rather than about importance: a list of twenty textures has to
        // stay readable, and Kind is the one an author sets on nearly every image.
        //
        // Every change handler is registered once per POOLED element and reads its resource from the
        // control's own userData - the same hazard BaseLevelResourceView's own MakeItem comment
        // describes. Registering per bind would stack one handler per rebind, and a row is rebound
        // every time the list scrolls.
        private void BindKind(VisualElement element, TextureResourceId resourceId)
        {
            var dropdown = element.Q<DropdownField>("texture-kind");
            if (dropdown == null) return;

            if (dropdown.userData == null)
                dropdown.RegisterValueChangedCallback(OnKindChanged);

            dropdown.userData = resourceId;
            dropdown.style.display = DisplayStyle.Flex;
            dropdown.choices = _kindChoices;

            var kind = GameData.Level.Resources.Textures.TryGetValue(resourceId, out var resource)
                ? resource.Kind
                : TextureKind.Auto;
            dropdown.SetValueWithoutNotify(_kindChoices[IndexOf(KindOrder, kind)]);
        }

        private void BindDetails(VisualElement element, TextureResourceId resourceId)
        {
            var foldout = element.Q<Foldout>("texture-details");
            var alpha = element.Q<DropdownField>("texture-alpha");
            var sampling = element.Q<DropdownField>("texture-sampling");
            var compression = element.Q<DropdownField>("texture-compression");
            var wrapU = element.Q<DropdownField>("texture-wrap-u");
            var wrapV = element.Q<DropdownField>("texture-wrap-v");
            var tilingX = element.Q<FloatField>("texture-uv-tiling-x");
            var tilingY = element.Q<FloatField>("texture-uv-tiling-y");
            var offsetX = element.Q<FloatField>("texture-uv-offset-x");
            var offsetY = element.Q<FloatField>("texture-uv-offset-y");
            var report = element.Q<Label>("texture-report");
            if (foldout == null || alpha == null || sampling == null || compression == null
                || wrapU == null || wrapV == null || report == null) return;
            if (tilingX == null || tilingY == null || offsetX == null || offsetY == null) return;

            if (foldout.userData == null)
            {
                foldout.RegisterValueChangedCallback(OnDetailsToggled);
                alpha.RegisterValueChangedCallback(OnAlphaChanged);
                sampling.RegisterValueChangedCallback(OnSamplingChanged);
                compression.RegisterValueChangedCallback(OnCompressionChanged);
                wrapU.RegisterValueChangedCallback(OnWrapUChanged);
                wrapV.RegisterValueChangedCallback(OnWrapVChanged);
                tilingX.RegisterValueChangedCallback(OnUVChanged);
                tilingY.RegisterValueChangedCallback(OnUVChanged);
                offsetX.RegisterValueChangedCallback(OnUVChanged);
                offsetY.RegisterValueChangedCallback(OnUVChanged);

                foldout.text = _text?.GetOr(KeyDetails, "Import") ?? "Import";
                alpha.label = _text?.GetOr(KeyAlphaLabel, "Alpha") ?? "Alpha";
                sampling.label = _text?.GetOr(KeySamplingLabel, "Sampling") ?? "Sampling";
                compression.label = _text?.GetOr(KeyCompressionLabel, "Compression") ?? "Compression";
                wrapU.label = _text?.GetOr(KeyWrapULabel, "Wrapping X") ?? "Wrapping X";
                wrapV.label = _text?.GetOr(KeyWrapVLabel, "Wrapping Y") ?? "Wrapping Y";
                tilingX.label = _text?.GetOr(KeyUVTilingXLabel, "Tiling X") ?? "Tiling X";
                tilingY.label = _text?.GetOr(KeyUVTilingYLabel, "Tiling Y") ?? "Tiling Y";
                offsetX.label = _text?.GetOr(KeyUVOffsetXLabel, "Offset X") ?? "Offset X";
                offsetY.label = _text?.GetOr(KeyUVOffsetYLabel, "Offset Y") ?? "Offset Y";

                // A LABEL NAMES A FIELD AND A TOOLTIP EXPLAINS WHAT ITS VALUES DO, which is the whole
                // reason four of these five need one: Allow against Refuse, and Smooth against Sharp,
                // are pairs whose consequence no label can carry. They are set here rather than in the
                // UXML for the reason the labels are - a row is a POOLED element, so markup would
                // describe whichever resource it happens to be showing. Kind keeps its own tooltip in
                // the UXML, since it sits on the collapsed row and carries no label at all.
                alpha.tooltip = _text?.GetOr(KeyAlphaTip, string.Empty) ?? string.Empty;
                sampling.tooltip = _text?.GetOr(KeySamplingTip, string.Empty) ?? string.Empty;
                compression.tooltip = _text?.GetOr(KeyCompressionTip, string.Empty) ?? string.Empty;
                wrapU.tooltip = _text?.GetOr(KeyWrapUTip, string.Empty) ?? string.Empty;
                wrapV.tooltip = _text?.GetOr(KeyWrapVTip, string.Empty) ?? string.Empty;

                // ONE TOOLTIP ON ALL FOUR, because what needs explaining is not any single number
                // but how they stack: these four ARE what an object samples while its own UVs track
                // is empty, and any keyframe on that track overrides them entirely. A field that
                // does nothing for most objects in the level is exactly the one whose tooltip an
                // author goes looking for.
                tilingX.tooltip = offsetX.tooltip = tilingY.tooltip = offsetY.tooltip =
                    _text?.GetOr(KeyUVTip, string.Empty) ?? string.Empty;
            }

            foldout.userData = alpha.userData = sampling.userData = compression.userData =
                wrapU.userData = wrapV.userData = resourceId;
            tilingX.userData = tilingY.userData = offsetX.userData = offsetY.userData = resourceId;
            foldout.style.display = DisplayStyle.Flex;
            alpha.choices = _alphaChoices;
            sampling.choices = _samplingChoices;
            compression.choices = _compressionChoices;
            wrapU.choices = _wrapChoices;
            wrapV.choices = _wrapChoices;

            var resource = GameData.Level.Resources.Textures.GetValueOrDefault(resourceId);
            alpha.SetValueWithoutNotify(_alphaChoices[IndexOf(AlphaOrder, resource?.Alpha ?? TextureAlpha.Auto)]);
            sampling.SetValueWithoutNotify(_samplingChoices[
                IndexOf(SamplingOrder, resource?.Sampling ?? TextureSampling.Auto)]);
            compression.SetValueWithoutNotify(_compressionChoices[
                IndexOf(CompressionOrder, resource?.Compression ?? TextureCompressionKind.Auto)]);
            wrapU.SetValueWithoutNotify(_wrapChoices[IndexOf(WrapOrder, resource?.WrapU ?? TextureWrapKind.Clamp)]);
            wrapV.SetValueWithoutNotify(_wrapChoices[IndexOf(WrapOrder, resource?.WrapV ?? TextureWrapKind.Clamp)]);

            var uv = resource?.TextureResourceUV;
            tilingX.SetValueWithoutNotify(uv?.X ?? ValueRules.DefaultUvX);
            tilingY.SetValueWithoutNotify(uv?.Y ?? ValueRules.DefaultUvY);
            offsetX.SetValueWithoutNotify(uv?.Z ?? ValueRules.DefaultUvZ);
            offsetY.SetValueWithoutNotify(uv?.W ?? ValueRules.DefaultUvW);

            var expanded = _expanded.Contains(resourceId);
            foldout.SetValueWithoutNotify(expanded);

            // Unconditional, then refilled only when expanded: without the clear, a recycled row that
            // arrives expanded shows the resource it USED to hold until the read below replaces it.
            report.text = string.Empty;
            if (expanded) report.text = Describe(resourceId);
        }

        private void OnDetailsToggled(ChangeEvent<bool> evt)
        {
            if (evt.target is not Foldout foldout) return;
            if (foldout.userData is not TextureResourceId resourceId) return;

            if (evt.newValue) _expanded.Add(resourceId);
            else _expanded.Remove(resourceId);

            var report = foldout.Q<Label>("texture-report");
            if (report != null) report.text = evt.newValue ? Describe(resourceId) : string.Empty;
        }

        // ALL FOUR FIELDS SHARE ONE HANDLER AND IT SENDS ALL FOUR NUMBERS, the same shape the two
        // wrap dropdowns take: a UV rect is one authored answer about how the picture maps, so one
        // entry in history is what an author undoing it expects. The three the author did not touch
        // are read back off the row rather than off the model, so an edit made while another field
        // still holds an uncommitted value cannot silently revert it.
        //
        // Clamped to the same range the model carries (RuleIVector4InRange on TextureResourceUV), so
        // a typed-in absurdity is refused where it is typed rather than by a validation issue after
        // the fact.
        private void OnUVChanged(ChangeEvent<float> evt)
        {
            if (evt.target is not FloatField field) return;
            if (field.userData is not TextureResourceId resourceId) return;

            var row = field.parent;
            var tilingX = row?.Q<FloatField>("texture-uv-tiling-x");
            var tilingY = row?.Q<FloatField>("texture-uv-tiling-y");
            var offsetX = row?.Q<FloatField>("texture-uv-offset-x");
            var offsetY = row?.Q<FloatField>("texture-uv-offset-y");
            if (tilingX == null || tilingY == null || offsetX == null || offsetY == null) return;

            var value = new Vector4Value(
                Clamp(tilingX.value), Clamp(tilingY.value),
                Clamp(offsetX.value), Clamp(offsetY.value));

            tilingX.SetValueWithoutNotify(value.X);
            tilingY.SetValueWithoutNotify(value.Y);
            offsetX.SetValueWithoutNotify(value.Z);
            offsetY.SetValueWithoutNotify(value.W);

            ResourcesService.SetTextureUV(resourceId, value);
        }

        private static float Clamp(float value)
            => Mathf.Clamp(float.IsNaN(value) ? 0f : value, ValueRules.MinUv, ValueRules.MaxUv);

        private void OnKindChanged(ChangeEvent<string> evt)
        {
            if (evt.target is not DropdownField dropdown) return;
            if (dropdown.userData is not TextureResourceId resourceId) return;

            var index = Mathf.Clamp(dropdown.index, 0, KindOrder.Length - 1);
            ResourcesService.SetTextureKind(resourceId, KindOrder[index]).Forget();
        }

        private void OnAlphaChanged(ChangeEvent<string> evt)
        {
            if (evt.target is not DropdownField dropdown) return;
            if (dropdown.userData is not TextureResourceId resourceId) return;

            var index = Mathf.Clamp(dropdown.index, 0, AlphaOrder.Length - 1);
            ResourcesService.SetTextureAlpha(resourceId, AlphaOrder[index]).Forget();
        }

        private void OnSamplingChanged(ChangeEvent<string> evt)
        {
            if (evt.target is not DropdownField dropdown) return;
            if (dropdown.userData is not TextureResourceId resourceId) return;

            var index = Mathf.Clamp(dropdown.index, 0, SamplingOrder.Length - 1);
            ResourcesService.SetTextureSampling(resourceId, SamplingOrder[index]).Forget();
        }

        private void OnCompressionChanged(ChangeEvent<string> evt)
        {
            if (evt.target is not DropdownField dropdown) return;
            if (dropdown.userData is not TextureResourceId resourceId) return;

            var index = Mathf.Clamp(dropdown.index, 0, CompressionOrder.Length - 1);
            ResourcesService.SetTextureCompression(resourceId, CompressionOrder[index]).Forget();
        }

        // EACH AXIS SENDS THE OTHER ONE TOO, since the service takes the pair - which is what makes
        // one undo step out of one authored answer. The other value is read off the MODEL rather than
        // off the sibling dropdown: a pooled row holds whichever resource it was last bound to, and
        // a control is only guaranteed to agree with the model after its own bind.
        private void OnWrapUChanged(ChangeEvent<string> evt)
        {
            if (evt.target is not DropdownField dropdown) return;
            if (dropdown.userData is not TextureResourceId resourceId) return;

            var index = Mathf.Clamp(dropdown.index, 0, WrapOrder.Length - 1);
            var resource = GameData.Level.Resources.Textures.GetValueOrDefault(resourceId);
            ResourcesService.SetTextureWrap(resourceId, WrapOrder[index],
                resource?.WrapV ?? TextureWrapKind.Clamp).Forget();
        }

        private void OnWrapVChanged(ChangeEvent<string> evt)
        {
            if (evt.target is not DropdownField dropdown) return;
            if (dropdown.userData is not TextureResourceId resourceId) return;

            var index = Mathf.Clamp(dropdown.index, 0, WrapOrder.Length - 1);
            var resource = GameData.Level.Resources.Textures.GetValueOrDefault(resourceId);
            ResourcesService.SetTextureWrap(resourceId, resource?.WrapU ?? TextureWrapKind.Clamp,
                WrapOrder[index]).Forget();
        }

        // WHAT THE IMAGE ACTUALLY BECAME, read fresh every time rather than remembered. Both halves
        // are already in hand here - the file is on disk and the texture is in the registry - so a
        // stored report would only ever be a chance for the two to disagree.
        //
        // It is read SYNCHRONOUSLY, and only for a row the author has expanded: it is a few kilobytes
        // off a local file, once, on a click. A DirectUrl resource is deliberately not fetched - a
        // settings row must not issue a web request - and reports its source as unknown instead.
        private string Describe(TextureResourceId resourceId)
        {
            var header = ReadSourceHeader(resourceId);
            var facts = _registryManager.Textures.Indexes.TryGetValue(resourceId, out var entry)
                        && entry.Texture is Texture2D texture
                ? new TextureLoadFacts(header, true, texture.width, texture.height, texture.format,
                    texture.mipmapCount, texture.filterMode, texture.wrapModeU, texture.wrapModeV)
                : TextureLoadFacts.Unloaded(header);

            return TextureLoadReport.Describe(facts, Labels());
        }

        private TextureReportLabels Labels()
            => new(
                _text?.GetOr(KeyNotLoaded, "not loaded") ?? "not loaded",
                _text?.GetOr(KeyUnknownSource, "unknown source") ?? "unknown source",
                _text?.GetOr(KeyMips, "mips") ?? "mips",
                _text?.GetOr(KeyAlphaDropped, "alpha dropped") ?? "alpha dropped");

        private ImageHeader ReadSourceHeader(TextureResourceId resourceId)
        {
            if (!GameData.Level.Resources.Textures.TryGetValue(resourceId, out var resource)) return default;

            foreach (var source in resource.Sources)
            {
                var path = ResolveLocalPath(source);
                if (string.IsNullOrEmpty(path)) continue;

                var header = ReadHeader(path);
                if (header.IsValid) return header;
            }

            return default;
        }

        private string ResolveLocalPath(ResourceKey source)
        {
            switch (source.UriType)
            {
                case ResourceUriType.AbsolutePath:
                    return source.Uri;
                case ResourceUriType.LevelPath:
                    var combined = ResourceUtils.CombineUri(GameData.ResourceContext.LevelBase, source.Uri);
                    return combined != null && combined.StartsWith("file://")
                        ? combined.Substring("file://".Length)
                        : combined;
                default:
                    return null;
            }
        }

        // Best effort by design: a missing, locked or unreadable file is an invalid header, which the
        // report already renders as "unknown source". Nothing here may throw into a bind.
        private static ImageHeader ReadHeader(string path)
        {
            try
            {
                if (!File.Exists(path)) return default;

                using var stream = File.OpenRead(path);
                var length = (int)Mathf.Min(HeaderProbeBytes, stream.Length);
                var bytes = new byte[length];

                var read = 0;
                while (read < length)
                {
                    var step = stream.Read(bytes, read, length - read);
                    if (step <= 0) break;
                    read += step;
                }

                return ImageHeaderReader.Read(bytes);
            }
            catch (IOException)
            {
                return default;
            }
            catch (System.UnauthorizedAccessException)
            {
                return default;
            }
        }

        private void Fill<TEnum>(List<string> choices, TEnum[] order) where TEnum : struct, System.Enum
        {
            choices.Clear();
            foreach (var value in order)
                choices.Add(_text?.GetOr(EnumKeys.Key(value), value.ToString()) ?? value.ToString());
        }

        private static int IndexOf<TEnum>(TEnum[] order, TEnum value) where TEnum : struct, System.Enum
        {
            for (var i = 0; i < order.Length; i++)
                if (EqualityComparer<TEnum>.Default.Equals(order[i], value))
                    return i;
            return 0;
        }

        private const string KeyDetails = "level_resources_texture-details";
        private const string KeyAlphaLabel = "level_resources_texture-alpha";
        private const string KeySamplingLabel = "level_resources_texture-sampling";
        private const string KeyCompressionLabel = "level_resources_texture-compression";
        private const string KeyWrapULabel = "level_resources_texture-wrap-u";
        private const string KeyWrapVLabel = "level_resources_texture-wrap-v";
        private const string KeyAlphaTip = "level_resources_texture-alpha_tooltip";
        private const string KeySamplingTip = "level_resources_texture-sampling_tooltip";
        private const string KeyCompressionTip = "level_resources_texture-compression_tooltip";
        private const string KeyWrapUTip = "level_resources_texture-wrap-u_tooltip";
        private const string KeyWrapVTip = "level_resources_texture-wrap-v_tooltip";
        private const string KeyUVTilingXLabel = "level_resources_texture-uv-tiling-x";
        private const string KeyUVTilingYLabel = "level_resources_texture-uv-tiling-y";
        private const string KeyUVOffsetXLabel = "level_resources_texture-uv-offset-x";
        private const string KeyUVOffsetYLabel = "level_resources_texture-uv-offset-y";
        private const string KeyUVTip = "level_resources_texture-uv_tooltip";
        private const string KeyNotLoaded = "level_resources_texture-report-not-loaded";
        private const string KeyUnknownSource = "level_resources_texture-report-source-unknown";
        private const string KeyMips = "level_resources_texture-report-mips";
        private const string KeyAlphaDropped = "level_resources_texture-report-alpha-dropped";

        // A tab: ButtonMaskGroupWrapper hides it whenever another one is picked, so it leaves the
        // panel while unselected, and anything it schedules waits for the next show.
        // Docs/Plans/UI_PANEL_COST_PLAN.md sets the conditions.
        protected override bool DetachWhenHidden => true;
    }
}