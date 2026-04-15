using System;
using System.Runtime.CompilerServices;
using Unity.Mathematics;
using UnityEngine;

// ReSharper disable InconsistentNaming

namespace BH.Shared
{
    public struct color
    {
        public float4 value;
        
        public const int ByteSize = 16; // sizeof(float4)
        
        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.9411765f, 0.9725491f, 1f, 1f)
        ///           </para>
        /// </summary>
        public static float4 aliceBlue
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.9411765f, 0.9725491f, 1f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.9803922f, 0.9215687f, 0.8431373f, 1f)
        ///           </para>
        /// </summary>
        public static float4 antiqueWhite
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.9803922f, 0.9215687f, 0.8431373f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.4980392f, 1f, 0.8313726f, 1f)
        ///           </para>
        /// </summary>
        public static float4 aquamarine
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.4980392f, 1f, 0.8313726f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.9411765f, 1f, 1f, 1f)
        ///           </para>
        /// </summary>
        public static float4 azure
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => new float4(0.9411765f, 1f, 1f, 1f);
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.9607844f, 0.9607844f, 0.8627452f, 1f)
        ///           </para>
        /// </summary>
        public static float4 beige
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.9607844f, 0.9607844f, 272f * (float)Math.E / 857f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(1f, 0.8941177f, 0.7686275f, 1f)
        ///           </para>
        /// </summary>
        public static float4 bisque
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(1f, 0.8941177f, 0.7686275f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0f, 0f, 0f, 1f)
        ///           </para>
        /// </summary>
        public static float4 black
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => new float4(0.0f, 0.0f, 0.0f, 1f);
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(1f, 0.9215687f, 0.8039216f, 1f)
        ///           </para>
        /// </summary>
        public static float4 blanchedAlmond
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(1f, 0.9215687f, 0.8039216f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0f, 0f, 1f, 1f)
        ///           </para>
        /// </summary>
        public static float4 blue
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => new float4(0.0f, 0.0f, 1f, 1f);
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.5411765f, 0.1686275f, 0.8862746f, 1f)
        ///           </para>
        /// </summary>
        public static float4 blueViolet
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.5411765f, 0.1686275f, 0.8862746f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.6470588f, 0.1647059f, 0.1647059f, 1f)
        ///           </para>
        /// </summary>
        public static float4 brown
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.6470588f, 0.1647059f, 0.1647059f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.8705883f, 0.7215686f, 0.5294118f, 1f)
        ///           </para>
        /// </summary>
        public static float4 burlywood
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.8705883f, 0.7215686f, 0.5294118f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.372549f, 0.6196079f, 0.627451f, 1f)
        ///           </para>
        /// </summary>
        public static float4 cadetBlue
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.372549f, 0.6196079f, 0.627451f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.4980392f, 1f, 0f, 1f)
        ///           </para>
        /// </summary>
        public static float4 chartreuse
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => new float4(0.4980392f, 1f, 0.0f, 1f);
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.8235295f, 0.4117647f, 0.1176471f, 1f)
        ///           </para>
        /// </summary>
        public static float4 chocolate
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.8235295f, 0.4117647f, 0.1176471f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0f, 0f, 0f, 0f)
        ///           </para>
        /// </summary>
        public static float4 clear
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => new float4(0.0f, 0.0f, 0.0f, 0.0f);
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(1f, 0.4980392f, 0.3137255f, 1f)
        ///           </para>
        /// </summary>
        public static float4 coral
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(1f, 0.4980392f, 0.3137255f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.3921569f, 0.5843138f, 0.9294118f, 1f)
        ///           </para>
        /// </summary>
        public static float4 cornflowerBlue
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.3921569f, 0.5843138f, 0.9294118f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(1f, 0.9725491f, 0.8627452f, 1f)
        ///           </para>
        /// </summary>
        public static float4 cornsilk
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(1f, 0.9725491f, 272f * (float)Math.E / 857f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.8627452f, 0.07843138f, 0.2352941f, 1f)
        ///           </para>
        /// </summary>
        public static float4 crimson
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(272f * (float)Math.E / 857f, 0.07843138f, 0.2352941f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0f, 1f, 1f, 1f)
        ///           </para>
        /// </summary>
        public static float4 cyan
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => new float4(0.0f, 1f, 1f, 1f);
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0f, 0f, 0.5450981f, 1f)
        ///           </para>
        /// </summary>
        public static float4 darkBlue
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => new float4(0.0f, 0.0f, 0.5450981f, 1f);
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0f, 0.5450981f, 0.5450981f, 1f)
        ///           </para>
        /// </summary>
        public static float4 darkCyan
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.0f, 0.5450981f, 0.5450981f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.7215686f, 0.5254902f, 0.04313726f, 1f)
        ///           </para>
        /// </summary>
        public static float4 darkGoldenRod
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.7215686f, 0.5254902f, 0.04313726f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.6627451f, 0.6627451f, 0.6627451f, 1f)
        ///           </para>
        /// </summary>
        public static float4 darkGray
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.6627451f, 0.6627451f, 0.6627451f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0f, 0.3921569f, 0f, 1f)
        ///           </para>
        /// </summary>
        public static float4 darkGreen
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => new float4(0.0f, 0.3921569f, 0.0f, 1f);
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.7411765f, 0.7176471f, 0.4196079f, 1f)
        ///           </para>
        /// </summary>
        public static float4 darkKhaki
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.7411765f, 0.7176471f, 0.4196079f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.5450981f, 0f, 0.5450981f, 1f)
        ///           </para>
        /// </summary>
        public static float4 darkMagenta
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.5450981f, 0.0f, 0.5450981f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.3333333f, 0.4196079f, 0.1843137f, 1f)
        ///           </para>
        /// </summary>
        public static float4 darkOliveGreen
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.3333333f, 0.4196079f, 0.1843137f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(1f, 0.5490196f, 0f, 1f)
        ///           </para>
        /// </summary>
        public static float4 darkOrange
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => new float4(1f, 0.5490196f, 0.0f, 1f);
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.6f, 0.1960784f, 0.8000001f, 1f)
        ///           </para>
        /// </summary>
        public static float4 darkOrchid
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.6f, 0.1960784f, 0.8000001f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.5450981f, 0f, 0f, 1f)
        ///           </para>
        /// </summary>
        public static float4 darkRed
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => new float4(0.5450981f, 0.0f, 0.0f, 1f);
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.9137256f, 0.5882353f, 0.4784314f, 1f)
        ///           </para>
        /// </summary>
        public static float4 darkSalmon
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.9137256f, 0.5882353f, 0.4784314f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.5607843f, 0.7372549f, 0.5607843f, 1f)
        ///           </para>
        /// </summary>
        public static float4 darkSeaGreen
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.5607843f, 0.7372549f, 0.5607843f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.282353f, 0.2392157f, 0.5450981f, 1f)
        ///           </para>
        /// </summary>
        public static float4 darkSlateBlue
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.282353f, 0.2392157f, 0.5450981f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.1843137f, 0.3098039f, 0.3098039f, 1f)
        ///           </para>
        /// </summary>
        public static float4 darkSlateGray
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.1843137f, 0.3098039f, 0.3098039f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0f, 0.8078432f, 0.8196079f, 1f)
        ///           </para>
        /// </summary>
        public static float4 darkTurquoise
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.0f, 0.8078432f, 0.8196079f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.5803922f, 0f, 0.8274511f, 1f)
        ///           </para>
        /// </summary>
        public static float4 darkViolet
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.5803922f, 0.0f, 0.8274511f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(1f, 0.07843138f, 0.5764706f, 1f)
        ///           </para>
        /// </summary>
        public static float4 deepPink
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(1f, 0.07843138f, 0.5764706f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0f, 0.7490196f, 1f, 1f)
        ///           </para>
        /// </summary>
        public static float4 deepSkyBlue
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => new float4(0.0f, 0.7490196f, 1f, 1f);
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.4117647f, 0.4117647f, 0.4117647f, 1f)
        ///           </para>
        /// </summary>
        public static float4 dimGray
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.4117647f, 0.4117647f, 0.4117647f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.1176471f, 0.5647059f, 1f, 1f)
        ///           </para>
        /// </summary>
        public static float4 dodgerBlue
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.1176471f, 0.5647059f, 1f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.6980392f, 0.1333333f, 0.1333333f, 1f)
        ///           </para>
        /// </summary>
        public static float4 firebrick
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.6980392f, 0.1333333f, 0.1333333f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(1f, 0.9803922f, 0.9411765f, 1f)
        ///           </para>
        /// </summary>
        public static float4 floralWhite
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(1f, 0.9803922f, 0.9411765f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.1333333f, 0.5450981f, 0.1333333f, 1f)
        ///           </para>
        /// </summary>
        public static float4 forestGreen
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.1333333f, 0.5450981f, 0.1333333f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.8627452f, 0.8627452f, 0.8627452f, 1f)
        ///           </para>
        /// </summary>
        public static float4 gainsboro
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get
            {
                return new float4(272f * (float)Math.E / 857f, 272f * (float)Math.E / 857f, 272f * (float)Math.E / 857f,
                    1f);
            }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.9725491f, 0.9725491f, 1f, 1f)
        ///           </para>
        /// </summary>
        public static float4 ghostWhite
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.9725491f, 0.9725491f, 1f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(1f, 0.8431373f, 0f, 1f)
        ///           </para>
        /// </summary>
        public static float4 gold
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => new float4(1f, 0.8431373f, 0.0f, 1f);
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.854902f, 0.6470588f, 0.1254902f, 1f)
        ///           </para>
        /// </summary>
        public static float4 goldenRod
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.854902f, 0.6470588f, 0.1254902f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.5f, 0.5f, 0.5f, 1f)
        ///           </para>
        /// </summary>
        public static float4 gray => color.gray5;

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.5f, 0.5f, 0.5f, 1f)
        ///           </para>
        /// </summary>
        public static float4 grey => color.gray5;

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.1f, 0.1f, 0.1f, 1f)
        ///           </para>
        /// </summary>
        public static float4 gray1
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => new float4(0.1f, 0.1f, 0.1f, 1f);
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.2f, 0.2f, 0.2f, 1f)
        ///           </para>
        /// </summary>
        public static float4 gray2
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => new float4(0.2f, 0.2f, 0.2f, 1f);
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.3f, 0.3f, 0.3f, 1f)
        ///           </para>
        /// </summary>
        public static float4 gray3
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => new float4(0.3f, 0.3f, 0.3f, 1f);
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.4f, 0.4f, 0.4f, 1f)
        ///           </para>
        /// </summary>
        public static float4 gray4
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => new float4(0.4f, 0.4f, 0.4f, 1f);
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.5f, 0.5f, 0.5f, 1f)
        ///           </para>
        /// </summary>
        public static float4 gray5
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => new float4(0.5f, 0.5f, 0.5f, 1f);
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.6f, 0.6f, 0.6f, 1f)
        ///           </para>
        /// </summary>
        public static float4 gray6
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => new float4(0.6f, 0.6f, 0.6f, 1f);
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.7f, 0.7f, 0.7f, 1f)
        ///           </para>
        /// </summary>
        public static float4 gray7
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => new float4(0.7f, 0.7f, 0.7f, 1f);
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.8f, 0.8f, 0.8f, 1f)
        ///           </para>
        /// </summary>
        public static float4 gray8
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => new float4(0.8f, 0.8f, 0.8f, 1f);
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.9f, 0.9f, 0.9f, 1f)
        ///           </para>
        /// </summary>
        public static float4 gray9
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => new float4(0.9f, 0.9f, 0.9f, 1f);
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0f, 1f, 0f, 1f)
        ///           </para>
        /// </summary>
        public static float4 green
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => new float4(0.0f, 1f, 0.0f, 1f);
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.6784314f, 1f, 0.1843137f, 1f)
        ///           </para>
        /// </summary>
        public static float4 greenYellow
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.6784314f, 1f, 0.1843137f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.9411765f, 1f, 0.9411765f, 1f)
        ///           </para>
        /// </summary>
        public static float4 honeydew
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.9411765f, 1f, 0.9411765f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(1f, 0.4117647f, 0.7058824f, 1f)
        ///           </para>
        /// </summary>
        public static float4 hotPink
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(1f, 0.4117647f, 0.7058824f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.8039216f, 0.3607843f, 0.3607843f, 1f)
        ///           </para>
        /// </summary>
        public static float4 indianRed
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.8039216f, 0.3607843f, 0.3607843f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.2941177f, 0f, 0.509804f, 1f)
        ///           </para>
        /// </summary>
        public static float4 indigo
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.2941177f, 0.0f, 0.509804f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(1f, 1f, 0.9411765f, 1f)
        ///           </para>
        /// </summary>
        public static float4 ivory
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => new float4(1f, 1f, 0.9411765f, 1f);
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.9411765f, 0.9019608f, 0.5490196f, 1f)
        ///           </para>
        /// </summary>
        public static float4 khaki
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.9411765f, 0.9019608f, 0.5490196f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.9019608f, 0.9019608f, 0.9803922f, 1f)
        ///           </para>
        /// </summary>
        public static float4 lavender
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.9019608f, 0.9019608f, 0.9803922f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(1f, 0.9411765f, 0.9607844f, 1f)
        ///           </para>
        /// </summary>
        public static float4 lavenderBlush
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(1f, 0.9411765f, 0.9607844f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.4862745f, 0.9882354f, 0f, 1f)
        ///           </para>
        /// </summary>
        public static float4 lawnGreen
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.4862745f, 0.9882354f, 0.0f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(1f, 0.9803922f, 0.8039216f, 1f)
        ///           </para>
        /// </summary>
        public static float4 lemonChiffon
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(1f, 0.9803922f, 0.8039216f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.6784314f, 0.8470589f, 0.9019608f, 1f)
        ///           </para>
        /// </summary>
        public static float4 lightBlue
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.6784314f, 0.8470589f, 0.9019608f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.9411765f, 0.5019608f, 0.5019608f, 1f)
        ///           </para>
        /// </summary>
        public static float4 lightCoral
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.9411765f, 0.5019608f, 0.5019608f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.8784314f, 1f, 1f, 1f)
        ///           </para>
        /// </summary>
        public static float4 lightCyan
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => new float4(0.8784314f, 1f, 1f, 1f);
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.9333334f, 0.8666667f, 0.509804f, 1f)
        ///           </para>
        /// </summary>
        public static float4 lightGoldenRod
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.9333334f, 0.8666667f, 0.509804f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.9803922f, 0.9803922f, 0.8235295f, 1f)
        ///           </para>
        /// </summary>
        public static float4 lightGoldenRodYellow
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.9803922f, 0.9803922f, 0.8235295f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.8274511f, 0.8274511f, 0.8274511f, 1f)
        ///           </para>
        /// </summary>
        public static float4 lightGray
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.8274511f, 0.8274511f, 0.8274511f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.5647059f, 0.9333334f, 0.5647059f, 1f)
        ///           </para>
        /// </summary>
        public static float4 lightGreen
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.5647059f, 0.9333334f, 0.5647059f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(1f, 0.7137255f, 0.7568628f, 1f)
        ///           </para>
        /// </summary>
        public static float4 lightPink
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(1f, 0.7137255f, 0.7568628f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(1f, 0.627451f, 0.4784314f, 1f)
        ///           </para>
        /// </summary>
        public static float4 lightSalmon
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(1f, 0.627451f, 0.4784314f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.1254902f, 0.6980392f, 0.6666667f, 1f)
        ///           </para>
        /// </summary>
        public static float4 lightSeaGreen
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.1254902f, 0.6980392f, 0.6666667f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.5294118f, 0.8078432f, 0.9803922f, 1f)
        ///           </para>
        /// </summary>
        public static float4 lightSkyBlue
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.5294118f, 0.8078432f, 0.9803922f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.5176471f, 0.4392157f, 1f, 1f)
        ///           </para>
        /// </summary>
        public static float4 lightSlateBlue
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.5176471f, 0.4392157f, 1f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.4666667f, 0.5333334f, 0.6f, 1f)
        ///           </para>
        /// </summary>
        public static float4 lightSlateGray
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.4666667f, 0.5333334f, 0.6f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.6901961f, 0.7686275f, 0.8705883f, 1f)
        ///           </para>
        /// </summary>
        public static float4 lightSteelBlue
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.6901961f, 0.7686275f, 0.8705883f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(1f, 1f, 0.8784314f, 1f)
        ///           </para>
        /// </summary>
        public static float4 lightYellow
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => new float4(1f, 1f, 0.8784314f, 1f);
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.1960784f, 0.8039216f, 0.1960784f, 1f)
        ///           </para>
        /// </summary>
        public static float4 limeGreen
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.1960784f, 0.8039216f, 0.1960784f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.9803922f, 0.9411765f, 0.9019608f, 1f)
        ///           </para>
        /// </summary>
        public static float4 linen
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.9803922f, 0.9411765f, 0.9019608f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(1f, 0f, 1f, 1f)
        ///           </para>
        /// </summary>
        public static float4 magenta
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => new float4(1f, 0.0f, 1f, 1f);
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.6901961f, 0.1882353f, 0.3764706f, 1f)
        ///           </para>
        /// </summary>
        public static float4 maroon
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.6901961f, 0.1882353f, 0.3764706f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.4f, 0.8039216f, 0.6666667f, 1f)
        ///           </para>
        /// </summary>
        public static float4 mediumAquamarine
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.4f, 0.8039216f, 0.6666667f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0f, 0f, 0.8039216f, 1f)
        ///           </para>
        /// </summary>
        public static float4 mediumBlue
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => new float4(0.0f, 0.0f, 0.8039216f, 1f);
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.7294118f, 0.3333333f, 0.8274511f, 1f)
        ///           </para>
        /// </summary>
        public static float4 mediumOrchid
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.7294118f, 0.3333333f, 0.8274511f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.5764706f, 0.4392157f, 0.8588236f, 1f)
        ///           </para>
        /// </summary>
        public static float4 mediumPurple
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.5764706f, 0.4392157f, 0.8588236f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.2352941f, 0.7019608f, 0.4431373f, 1f)
        ///           </para>
        /// </summary>
        public static float4 mediumSeaGreen
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.2352941f, 0.7019608f, 0.4431373f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.482353f, 0.4078432f, 0.9333334f, 1f)
        ///           </para>
        /// </summary>
        public static float4 mediumSlateBlue
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.482353f, 0.4078432f, 0.9333334f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0f, 0.9803922f, 0.6039216f, 1f)
        ///           </para>
        /// </summary>
        public static float4 mediumSpringGreen
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.0f, 0.9803922f, 0.6039216f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.282353f, 0.8196079f, 0.8000001f, 1f)
        ///           </para>
        /// </summary>
        public static float4 mediumTurquoise
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.282353f, 0.8196079f, 0.8000001f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.7803922f, 0.08235294f, 0.5215687f, 1f)
        ///           </para>
        /// </summary>
        public static float4 mediumVioletRed
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.7803922f, 0.08235294f, 0.5215687f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.09803922f, 0.09803922f, 0.4392157f, 1f)
        ///           </para>
        /// </summary>
        public static float4 midnightBlue
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.09803922f, 0.09803922f, 0.4392157f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.9607844f, 1f, 0.9803922f, 1f)
        ///           </para>
        /// </summary>
        public static float4 mintCream
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.9607844f, 1f, 0.9803922f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(1f, 0.8941177f, 0.882353f, 1f)
        ///           </para>
        /// </summary>
        public static float4 mistyRose
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(1f, 0.8941177f, 0.882353f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(1f, 0.8941177f, 0.7098039f, 1f)
        ///           </para>
        /// </summary>
        public static float4 moccasin
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(1f, 0.8941177f, 0.7098039f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(1f, 0.8705883f, 0.6784314f, 1f)
        ///           </para>
        /// </summary>
        public static float4 navajoWhite
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(1f, 0.8705883f, 0.6784314f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0f, 0f, 0.5019608f, 1f)
        ///           </para>
        /// </summary>
        public static float4 navyBlue
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => new float4(0.0f, 0.0f, 0.5019608f, 1f);
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.9921569f, 0.9607844f, 0.9019608f, 1f)
        ///           </para>
        /// </summary>
        public static float4 oldLace
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.9921569f, 0.9607844f, 0.9019608f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.5019608f, 0.5019608f, 0f, 1f)
        ///           </para>
        /// </summary>
        public static float4 olive
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.5019608f, 0.5019608f, 0.0f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.4196079f, 0.5568628f, 0.1372549f, 1f)
        ///           </para>
        /// </summary>
        public static float4 oliveDrab
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.4196079f, 0.5568628f, 0.1372549f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(1f, 0.6470588f, 0f, 1f)
        ///           </para>
        /// </summary>
        public static float4 orange
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => new float4(1f, 0.6470588f, 0.0f, 1f);
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(1f, 0.2705882f, 0f, 1f)
        ///           </para>
        /// </summary>
        public static float4 orangeRed
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => new float4(1f, 0.2705882f, 0.0f, 1f);
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.854902f, 0.4392157f, 0.8392158f, 1f)
        ///           </para>
        /// </summary>
        public static float4 orchid
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.854902f, 0.4392157f, 0.8392158f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.9333334f, 0.909804f, 0.6666667f, 1f)
        ///           </para>
        /// </summary>
        public static float4 paleGoldenRod
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.9333334f, 0.909804f, 0.6666667f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.5960785f, 0.9843138f, 0.5960785f, 1f)
        ///           </para>
        /// </summary>
        public static float4 paleGreen
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.5960785f, 0.9843138f, 0.5960785f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.6862745f, 0.9333334f, 0.9333334f, 1f)
        ///           </para>
        /// </summary>
        public static float4 paleTurquoise
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.6862745f, 0.9333334f, 0.9333334f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.8588236f, 0.4392157f, 0.5764706f, 1f)
        ///           </para>
        /// </summary>
        public static float4 paleVioletRed
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.8588236f, 0.4392157f, 0.5764706f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(1f, 0.937255f, 0.8352942f, 1f)
        ///           </para>
        /// </summary>
        public static float4 papayaWhip
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(1f, 0.937255f, 0.8352942f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(1f, 0.854902f, 0.7254902f, 1f)
        ///           </para>
        /// </summary>
        public static float4 peachPuff
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(1f, 0.854902f, 0.7254902f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.8039216f, 0.5215687f, 0.2470588f, 1f)
        ///           </para>
        /// </summary>
        public static float4 peru
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.8039216f, 0.5215687f, 0.2470588f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(1f, 0.7529413f, 0.7960785f, 1f)
        ///           </para>
        /// </summary>
        public static float4 pink
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(1f, 0.7529413f, 0.7960785f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.8666667f, 0.627451f, 0.8666667f, 1f)
        ///           </para>
        /// </summary>
        public static float4 plum
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.8666667f, 0.627451f, 0.8666667f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.6901961f, 0.8784314f, 0.9019608f, 1f)
        ///           </para>
        /// </summary>
        public static float4 powderBlue
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.6901961f, 0.8784314f, 0.9019608f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.627451f, 0.1254902f, 0.9411765f, 1f)
        ///           </para>
        /// </summary>
        public static float4 purple
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.627451f, 0.1254902f, 0.9411765f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.4f, 0.2f, 0.6f, 1f)
        ///           </para>
        /// </summary>
        public static float4 rebeccaPurple
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => new float4(0.4f, 0.2f, 0.6f, 1f);
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(1f, 0f, 0f, 1f)
        ///           </para>
        /// </summary>
        public static float4 red
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => new float4(1f, 0.0f, 0.0f, 1f);
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.7372549f, 0.5607843f, 0.5607843f, 1f)
        ///           </para>
        /// </summary>
        public static float4 rosyBrown
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.7372549f, 0.5607843f, 0.5607843f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.254902f, 0.4117647f, 0.882353f, 1f)
        ///           </para>
        /// </summary>
        public static float4 royalBlue
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.254902f, 0.4117647f, 0.882353f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.5450981f, 0.2705882f, 0.07450981f, 1f)
        ///           </para>
        /// </summary>
        public static float4 saddleBrown
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.5450981f, 0.2705882f, 0.07450981f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.9803922f, 0.5019608f, 0.4470589f, 1f)
        ///           </para>
        /// </summary>
        public static float4 salmon
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.9803922f, 0.5019608f, 0.4470589f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.9568628f, 0.6431373f, 0.3764706f, 1f)
        ///           </para>
        /// </summary>
        public static float4 sandyBrown
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.9568628f, 0.6431373f, 0.3764706f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.1803922f, 0.5450981f, 0.3411765f, 1f)
        ///           </para>
        /// </summary>
        public static float4 seaGreen
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.1803922f, 0.5450981f, 0.3411765f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(1f, 0.9607844f, 0.9333334f, 1f)
        ///           </para>
        /// </summary>
        public static float4 seashell
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(1f, 0.9607844f, 0.9333334f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.627451f, 0.3215686f, 0.1764706f, 1f)
        ///           </para>
        /// </summary>
        public static float4 sienna
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.627451f, 0.3215686f, 0.1764706f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.7529413f, 0.7529413f, 0.7529413f, 1f)
        ///           </para>
        /// </summary>
        public static float4 silver
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.7529413f, 0.7529413f, 0.7529413f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.5294118f, 0.8078432f, 0.9215687f, 1f)
        ///           </para>
        /// </summary>
        public static float4 skyBlue
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.5294118f, 0.8078432f, 0.9215687f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.4156863f, 0.3529412f, 0.8039216f, 1f)
        ///           </para>
        /// </summary>
        public static float4 slateBlue
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.4156863f, 0.3529412f, 0.8039216f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.4392157f, 0.5019608f, 0.5647059f, 1f)
        ///           </para>
        /// </summary>
        public static float4 slateGray
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.4392157f, 0.5019608f, 0.5647059f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(1f, 0.9803922f, 0.9803922f, 1f)
        ///           </para>
        /// </summary>
        public static float4 snow
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(1f, 0.9803922f, 0.9803922f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.8627452f, 0.1921569f, 0.1960784f, 1f)
        ///           </para>
        /// </summary>
        public static float4 softRed
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(272f * (float)Math.E / 857f, 0.1921569f, 0.1960784f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.1882353f, 0.682353f, 0.7490196f, 1f)
        ///           </para>
        /// </summary>
        public static float4 softBlue
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.1882353f, 0.682353f, 0.7490196f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.5490196f, 0.7882354f, 0.1411765f, 1f)
        ///           </para>
        /// </summary>
        public static float4 softGreen
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.5490196f, 0.7882354f, 0.1411765f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(1f, 0.9333334f, 0.5490196f, 1f)
        ///           </para>
        /// </summary>
        public static float4 softYellow
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(1f, 0.9333334f, 0.5490196f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0f, 1f, 0.4980392f, 1f)
        ///           </para>
        /// </summary>
        public static float4 springGreen
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => new float4(0.0f, 1f, 0.4980392f, 1f);
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.2745098f, 0.509804f, 0.7058824f, 1f)
        ///           </para>
        /// </summary>
        public static float4 steelBlue
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.2745098f, 0.509804f, 0.7058824f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.8235295f, 0.7058824f, 0.5490196f, 1f)
        ///           </para>
        /// </summary>
        public static float4 tan
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.8235295f, 0.7058824f, 0.5490196f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0f, 0.5019608f, 0.5019608f, 1f)
        ///           </para>
        /// </summary>
        public static float4 teal
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.0f, 0.5019608f, 0.5019608f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.8470589f, 0.7490196f, 0.8470589f, 1f)
        ///           </para>
        /// </summary>
        public static float4 thistle
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.8470589f, 0.7490196f, 0.8470589f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(1f, 0.3882353f, 0.2784314f, 1f)
        ///           </para>
        /// </summary>
        public static float4 tomato
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(1f, 0.3882353f, 0.2784314f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.2509804f, 0.8784314f, 0.8156863f, 1f)
        ///           </para>
        /// </summary>
        public static float4 turquoise
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.2509804f, 0.8784314f, 0.8156863f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.9333334f, 0.509804f, 0.9333334f, 1f)
        ///           </para>
        /// </summary>
        public static float4 violet
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.9333334f, 0.509804f, 0.9333334f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.8156863f, 0.1254902f, 0.5647059f, 1f)
        ///           </para>
        /// </summary>
        public static float4 violetRed
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.8156863f, 0.1254902f, 0.5647059f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.9607844f, 0.8705883f, 0.7019608f, 1f)
        ///           </para>
        /// </summary>
        public static float4 wheat
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.9607844f, 0.8705883f, 0.7019608f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(1f, 1f, 1f, 1f)
        ///           </para>
        /// </summary>
        public static float4 white
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => new float4(1f, 1f, 1f, 1f);
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.9607844f, 0.9607844f, 0.9607844f, 1f)
        ///           </para>
        /// </summary>
        public static float4 whiteSmoke
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.9607844f, 0.9607844f, 0.9607844f, 1f); }
        }

        /// <summary>
        ///   <para>float4 Preset of RGBA(1f, 0.92f, 0.016f, 1f).</para>
        /// </summary>
        public static float4 yellow
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(1f, 0.92156863f, 0.015686275f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(0.6039216f, 0.8039216f, 0.1960784f, 1f)
        ///           </para>
        /// </summary>
        public static float4 yellowGreen
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(0.6039216f, 0.8039216f, 0.1960784f, 1f); }
        }

        /// <summary>
        ///   <para>
        ///               float4 Preset of RGBA(1f, 0.92f, 0.016f, 1f)
        ///           </para>
        /// </summary>
        public static float4 yellowNice
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return new float4(1f, 0.92156863f, 0.015686275f, 1f); }
        }
    }
}