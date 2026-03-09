using System;
using BHSDK.Models.Enum;
using BHSDK.Models.Enum.Values;
using BHSDK.Models.Interfaces.Components;

namespace BH.Core.Models.Components
{
    public ref struct Pos
    {
        public int Frame;
        public float X;
        public float Y;
        public float X2;
        public float Y2;
        public float Additional;
        public VectorType Type;
        public EaseType Ease;
    }
}