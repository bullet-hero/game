using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Resources;

namespace BH.Core.Models
{
    // The author's answers about one image, travelling together because they are consumed together
    // and are meaningless apart: TextureLoadPlanner needs all of them at once, and a loader carries
    // them without reading any. Grouping them is what kept ResourceContext from growing a field per
    // axis - which has now happened three times over, at no cost here.
    //
    // It is a Core type rather than an SDK one deliberately. The SDK owns each ANSWER; what it does
    // not own is the idea of bundling them for a load, which is this consumer's problem and would be
    // a second shape of TextureResource in the format if it lived there.

    /// <summary> What a level's author stated about one image, as the loader carries it. </summary>
    public readonly struct TextureAuthoring
    {
        /// <summary> What kind of picture it is. </summary>
        public readonly TextureKind Kind;

        /// <summary> Whether it uses the alpha channel its file carries. </summary>
        public readonly TextureAlpha Alpha;

        /// <summary> Whether it is drawn crisp or blurred. </summary>
        public readonly TextureSampling Sampling;

        /// <summary> Whether a lossy format may be used on it. </summary>
        public readonly TextureCompressionKind Compression;

        /// <summary> What it does past its left and right edges. </summary>
        public readonly TextureWrapKind WrapU;

        /// <summary> What it does past its top and bottom edges. </summary>
        public readonly TextureWrapKind WrapV;

        public TextureAuthoring(TextureKind kind, TextureAlpha alpha, TextureSampling sampling,
            TextureCompressionKind compression, TextureWrapKind wrapU, TextureWrapKind wrapV)
        {
            Kind = kind;
            Alpha = alpha;
            Sampling = sampling;
            Compression = compression;
            WrapU = wrapU;
            WrapV = wrapV;
        }

        /// <summary> Nothing stated - every axis at its own default, which is how an image with no
        /// TextureResource behind it (a level's cover) is loaded. </summary>
        public static TextureAuthoring Unstated
            => new(TextureKind.Auto, TextureAlpha.Auto, TextureSampling.Auto,
                TextureCompressionKind.Auto, TextureWrapKind.Clamp, TextureWrapKind.Clamp);

        /// <summary> What one resource states. </summary>
        public static TextureAuthoring Of(TextureResource resource)
            => resource == null
                ? Unstated
                : new TextureAuthoring(resource.Kind, resource.Alpha, resource.Sampling,
                    resource.Compression, resource.WrapU, resource.WrapV);

        public override string ToString()
            => $"{Kind}, {Alpha}, {Sampling}, {Compression}, {WrapU}/{WrapV}";
    }
}