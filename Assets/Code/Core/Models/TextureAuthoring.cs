using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Resources;

namespace BH.Core.Models
{
    // The author's three answers about one image, travelling together because they are consumed
    // together and are meaningless apart: TextureLoadPlanner needs all of them at once, and a loader
    // carries them without reading any. Grouping them is what kept ResourceContext from growing a
    // field per axis - the next one (a Cutout alpha, an importance hint) costs nothing here.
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

        /// <summary> What it does past its own edges. </summary>
        public readonly TextureWrapKind Wrap;

        public TextureAuthoring(TextureKind kind, TextureAlpha alpha, TextureWrapKind wrap)
        {
            Kind = kind;
            Alpha = alpha;
            Wrap = wrap;
        }

        /// <summary> Nothing stated - every axis at its own default, which is how an image with no
        /// TextureResource behind it (a level's cover) is loaded. </summary>
        public static TextureAuthoring Unstated
            => new(TextureKind.Auto, TextureAlpha.Auto, TextureWrapKind.Clamp);

        /// <summary> What one resource states. </summary>
        public static TextureAuthoring Of(TextureResource resource)
            => resource == null
                ? Unstated
                : new TextureAuthoring(resource.Kind, resource.Alpha, resource.Wrap);

        public override string ToString() => $"{Kind}, {Alpha}, {Wrap}";
    }
}
