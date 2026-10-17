using System.Collections.Generic;

namespace BH.Services.Root.Utils
{
    /// <summary> The panel's CJK fallback faces in authored order, and the reader's reorder of
    /// them. </summary>
    public static class UiFallbackFonts
    {
        /// <summary> One fallback face: its Addressables address and the family name its font
        /// carries. </summary>
        public readonly struct Face
        {
            public readonly string Address;
            public readonly string Family;

            public Face(string address, string family)
            {
                Address = address;
                Family = family;
            }
        }

        // The order is load-bearing: it decides the Han form of every shared ideograph.
        // Docs/Architecture/CJK_FONTS.md, "The interface".

        /// <summary> SC, TC, JP, KR - Simplified wins unless the reader moves their own face
        /// first. </summary>
        public static readonly Face[] Authored =
        {
            new("ui-font/NotoSansSC-Regular", "Noto Sans SC"),
            new("ui-font/NotoSansTC-Regular", "Noto Sans TC"),
            new("ui-font/NotoSansJP-Regular", "Noto Sans JP"),
            new("ui-font/NotoSansKR-Regular", "Noto Sans KR")
        };

        /// <summary> Family of the Han fallback moved to the front for a reader whose
        /// <c>HanScript.Tag</c> is <paramref name="hanTag"/>; null keeps the authored order. </summary>
        public static string FrontFamily(string hanTag) => hanTag switch
        {
            "zh-Hant" => "Noto Sans TC",
            "ja" => "Noto Sans JP",
            _ => null
        };

        /// <summary> Indices of <paramref name="families"/> in draw order: as given, except the
        /// <see cref="FrontFamily"/> of <paramref name="hanTag"/>, when present, moves to the
        /// front. </summary>
        public static int[] Arrange(IReadOnlyList<string> families, string hanTag)
        {
            var order = new int[families.Count];
            var front = FrontFamily(hanTag);
            var frontIndex = -1;
            if (front != null)
            {
                for (var i = 0; i < families.Count; i++)
                {
                    if (families[i] != front) continue;
                    frontIndex = i;
                    break;
                }
            }

            var next = 0;
            if (frontIndex >= 0) order[next++] = frontIndex;
            for (var i = 0; i < families.Count; i++)
            {
                if (i != frontIndex) order[next++] = i;
            }

            return order;
        }
    }
}