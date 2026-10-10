namespace BH.Core.Tests
{
    // FROZEN game-defined preset ids: a positive AudioResourceId / FontResourceId is written into level
    // files and resolved against THIS build, and licence coverage is stated as id RANGES, so renumbering
    // credits the wrong author. Append-only; never reuse a retired id. A second, independent statement.

    /// <summary> Every game-defined audio and font preset, as the ids they are frozen at. </summary>
    internal static class GamePresetCatalog
    {
        /// <summary> Localization-key asset name of the pack a built-in sound came from. </summary>
        public const string KenneyInterfaceSounds = "1_kenney_interface-sounds";
        /// <summary> The second shipped pack. </summary>
        public const string KenneyUiAudio = "2_kenney_ui-audio";

        /// <summary> One frozen preset: its id, the asset carrying it, what that asset points at,
        /// and - for audio - the pack it belongs to. </summary>
        internal readonly struct Row
        {
            /// <summary> The game-defined id, positive, unique within its family. </summary>
            public readonly int Id;
            /// <summary> Name of the preset asset itself, which is always "&lt;Id&gt;_&lt;something&gt;". </summary>
            public readonly string Asset;
            /// <summary> Name of the asset it references - an AudioClip, or a UniTextFont. </summary>
            public readonly string Target;
            /// <summary> Audio only: the pack asset's name. Null for a font. </summary>
            public readonly string Group;

            /// <summary> Built from all four halves; Group is omitted for a font. </summary>
            public Row(int id, string asset, string target, string group = null)
            {
                Id = id;
                Asset = asset;
                Target = target;
                Group = group;
            }
        }

        /// <summary> The 121 built-in sounds, in id order. </summary>
        public static readonly Row[] Audio =
        {
            new(  1, "1_back_001",          "back_001",         KenneyInterfaceSounds),
            new(  2, "2_back_002",          "back_002",         KenneyInterfaceSounds),
            new(  3, "3_back_003",          "back_003",         KenneyInterfaceSounds),
            new(  4, "4_back_004",          "back_004",         KenneyInterfaceSounds),
            new(  5, "5_bong_001",          "bong_001",         KenneyInterfaceSounds),
            new(  6, "6_click_001",         "click_001",        KenneyInterfaceSounds),
            new(  7, "7_click_002",         "click_002",        KenneyInterfaceSounds),
            new(  8, "8_click_003",         "click_003",        KenneyInterfaceSounds),
            new(  9, "9_click_004",         "click_004",        KenneyInterfaceSounds),
            new( 10, "10_click_005",        "click_005",        KenneyInterfaceSounds),
            new( 11, "11_close_001",        "close_001",        KenneyInterfaceSounds),
            new( 12, "12_close_002",        "close_002",        KenneyInterfaceSounds),
            new( 13, "13_close_003",        "close_003",        KenneyInterfaceSounds),
            new( 14, "14_close_004",        "close_004",        KenneyInterfaceSounds),
            new( 15, "15_confirmation_001", "confirmation_001", KenneyInterfaceSounds),
            new( 16, "16_confirmation_002", "confirmation_002", KenneyInterfaceSounds),
            new( 17, "17_confirmation_003", "confirmation_003", KenneyInterfaceSounds),
            new( 18, "18_confirmation_004", "confirmation_004", KenneyInterfaceSounds),
            new( 19, "19_drop_001",         "drop_001",         KenneyInterfaceSounds),
            new( 20, "20_drop_002",         "drop_002",         KenneyInterfaceSounds),
            new( 21, "21_drop_003",         "drop_003",         KenneyInterfaceSounds),
            new( 22, "22_drop_004",         "drop_004",         KenneyInterfaceSounds),
            new( 23, "23_error_001",        "error_001",        KenneyInterfaceSounds),
            new( 24, "24_error_002",        "error_002",        KenneyInterfaceSounds),
            new( 25, "25_error_003",        "error_003",        KenneyInterfaceSounds),
            new( 26, "26_error_004",        "error_004",        KenneyInterfaceSounds),
            new( 27, "27_error_005",        "error_005",        KenneyInterfaceSounds),
            new( 28, "28_error_006",        "error_006",        KenneyInterfaceSounds),
            new( 29, "29_error_007",        "error_007",        KenneyInterfaceSounds),
            new( 30, "30_error_008",        "error_008",        KenneyInterfaceSounds),
            new( 31, "31_glass_001",        "glass_001",        KenneyInterfaceSounds),
            new( 32, "32_glass_002",        "glass_002",        KenneyInterfaceSounds),
            new( 33, "33_glass_003",        "glass_003",        KenneyInterfaceSounds),
            new( 34, "34_glass_004",        "glass_004",        KenneyInterfaceSounds),
            new( 35, "35_glass_005",        "glass_005",        KenneyInterfaceSounds),
            new( 36, "36_glass_006",        "glass_006",        KenneyInterfaceSounds),
            new( 37, "37_glitch_001",       "glitch_001",       KenneyInterfaceSounds),
            new( 38, "38_glitch_002",       "glitch_002",       KenneyInterfaceSounds),
            new( 39, "39_glitch_003",       "glitch_003",       KenneyInterfaceSounds),
            new( 40, "40_glitch_004",       "glitch_004",       KenneyInterfaceSounds),
            new( 41, "41_maximize_001",     "maximize_001",     KenneyInterfaceSounds),
            new( 42, "42_maximize_002",     "maximize_002",     KenneyInterfaceSounds),
            new( 43, "43_maximize_003",     "maximize_003",     KenneyInterfaceSounds),
            new( 44, "44_maximize_004",     "maximize_004",     KenneyInterfaceSounds),
            new( 45, "45_maximize_005",     "maximize_005",     KenneyInterfaceSounds),
            new( 46, "46_maximize_006",     "maximize_006",     KenneyInterfaceSounds),
            new( 47, "47_maximize_007",     "maximize_007",     KenneyInterfaceSounds),
            new( 48, "48_maximize_008",     "maximize_008",     KenneyInterfaceSounds),
            new( 49, "49_maximize_009",     "maximize_009",     KenneyInterfaceSounds),
            new( 50, "50_minimize_001",     "minimize_001",     KenneyInterfaceSounds),
            new( 51, "51_minimize_002",     "minimize_002",     KenneyInterfaceSounds),
            new( 52, "52_minimize_003",     "minimize_003",     KenneyInterfaceSounds),
            new( 53, "53_minimize_004",     "minimize_004",     KenneyInterfaceSounds),
            new( 54, "54_minimize_005",     "minimize_005",     KenneyInterfaceSounds),
            new( 55, "55_minimize_006",     "minimize_006",     KenneyInterfaceSounds),
            new( 56, "56_minimize_007",     "minimize_007",     KenneyInterfaceSounds),
            new( 57, "57_minimize_008",     "minimize_008",     KenneyInterfaceSounds),
            new( 58, "58_minimize_009",     "minimize_009",     KenneyInterfaceSounds),
            new( 59, "59_open_001",         "open_001",         KenneyInterfaceSounds),
            new( 60, "60_open_002",         "open_002",         KenneyInterfaceSounds),
            new( 61, "61_open_003",         "open_003",         KenneyInterfaceSounds),
            new( 62, "62_open_004",         "open_004",         KenneyInterfaceSounds),
            new( 63, "63_pluck_001",        "pluck_001",        KenneyInterfaceSounds),
            new( 64, "64_pluck_002",        "pluck_002",        KenneyInterfaceSounds),
            new( 65, "65_question_001",     "question_001",     KenneyInterfaceSounds),
            new( 66, "66_question_002",     "question_002",     KenneyInterfaceSounds),
            new( 67, "67_question_003",     "question_003",     KenneyInterfaceSounds),
            new( 68, "68_question_004",     "question_004",     KenneyInterfaceSounds),
            new( 69, "69_scratch_001",      "scratch_001",      KenneyInterfaceSounds),
            new( 70, "70_scratch_002",      "scratch_002",      KenneyInterfaceSounds),
            new( 71, "71_scratch_003",      "scratch_003",      KenneyInterfaceSounds),
            new( 72, "72_scratch_004",      "scratch_004",      KenneyInterfaceSounds),
            new( 73, "73_scratch_005",      "scratch_005",      KenneyInterfaceSounds),
            new( 74, "74_scroll_001",       "scroll_001",       KenneyInterfaceSounds),
            new( 75, "75_scroll_002",       "scroll_002",       KenneyInterfaceSounds),
            new( 76, "76_scroll_003",       "scroll_003",       KenneyInterfaceSounds),
            new( 77, "77_scroll_004",       "scroll_004",       KenneyInterfaceSounds),
            new( 78, "78_scroll_005",       "scroll_005",       KenneyInterfaceSounds),
            new( 79, "79_select_001",       "select_001",       KenneyInterfaceSounds),
            new( 80, "80_select_002",       "select_002",       KenneyInterfaceSounds),
            new( 81, "81_select_003",       "select_003",       KenneyInterfaceSounds),
            new( 82, "82_select_004",       "select_004",       KenneyInterfaceSounds),
            new( 83, "83_select_005",       "select_005",       KenneyInterfaceSounds),
            new( 84, "84_select_006",       "select_006",       KenneyInterfaceSounds),
            new( 85, "85_select_007",       "select_007",       KenneyInterfaceSounds),
            new( 86, "86_select_008",       "select_008",       KenneyInterfaceSounds),
            new( 87, "87_switch_001",       "switch_001",       KenneyInterfaceSounds),
            new( 88, "88_switch_002",       "switch_002",       KenneyInterfaceSounds),
            new( 89, "89_switch_003",       "switch_003",       KenneyInterfaceSounds),
            new( 90, "90_switch_004",       "switch_004",       KenneyInterfaceSounds),
            new( 91, "91_switch_005",       "switch_005",       KenneyInterfaceSounds),
            new( 92, "92_switch_006",       "switch_006",       KenneyInterfaceSounds),
            new( 93, "93_switch_007",       "switch_007",       KenneyInterfaceSounds),
            new( 94, "94_tick_001",         "tick_001",         KenneyInterfaceSounds),
            new( 95, "95_tick_002",         "tick_002",         KenneyInterfaceSounds),
            new( 96, "96_tick_004",         "tick_004",         KenneyInterfaceSounds),
            new( 97, "97_toggle_001",       "toggle_001",       KenneyInterfaceSounds),
            new( 98, "98_toggle_002",       "toggle_002",       KenneyInterfaceSounds),
            new( 99, "99_toggle_003",       "toggle_003",       KenneyInterfaceSounds),
            new(100, "100_toggle_004",      "toggle_004",       KenneyInterfaceSounds),
            new(101, "101_click1",          "click1",           KenneyUiAudio),
            new(102, "102_click2",          "click2",           KenneyUiAudio),
            new(103, "103_click3",          "click3",           KenneyUiAudio),
            new(104, "104_click4",          "click4",           KenneyUiAudio),
            new(105, "105_click5",          "click5",           KenneyUiAudio),
            new(106, "106_mouseclick1",     "mouseclick1",      KenneyUiAudio),
            new(107, "107_mouserelease1",   "mouserelease1",    KenneyUiAudio),
            new(108, "108_rollover1",       "rollover1",        KenneyUiAudio),
            new(109, "109_rollover2",       "rollover2",        KenneyUiAudio),
            new(110, "110_rollover3",       "rollover3",        KenneyUiAudio),
            new(111, "111_rollover4",       "rollover4",        KenneyUiAudio),
            new(112, "112_rollover5",       "rollover5",        KenneyUiAudio),
            new(113, "113_rollover6",       "rollover6",        KenneyUiAudio),
            new(114, "114_switch1",         "switch1",          KenneyUiAudio),
            new(115, "115_switch2",         "switch2",          KenneyUiAudio),
            new(116, "116_switch3",         "switch3",          KenneyUiAudio),
            new(117, "117_switch4",         "switch4",          KenneyUiAudio),
            new(118, "118_switch5",         "switch5",          KenneyUiAudio),
            new(119, "119_switch6",         "switch6",          KenneyUiAudio),
            new(120, "120_switch7",         "switch7",          KenneyUiAudio),
            new(121, "121_switch8",         "switch8",          KenneyUiAudio),
        };

        /// <summary> The 10 built-in fonts, in id order. </summary>
        public static readonly Row[] Fonts =
        {
            new(  1, "1_NotoSans-Regular",     "NotoSans-Regular"),
            new(  2, "2_Roboto",               "Roboto-VariableFont_wdth,wght"),
            new(  3, "3_JetBrainsMono",        "JetBrainsMono-VariableFont_wght"),
            new(  4, "4_Play-Regular",         "Play-Regular"),
            new(  5, "5_ComicRelief-Regular",  "ComicRelief-Regular"),
            new(  6, "6_Oi-Regular",           "Oi-Regular"),
            new(  7, "7_PressStart2P-Regular", "PressStart2P-Regular"),
            new(  8, "8_Tiny5-Regular",        "Tiny5-Regular"),
            new(  9, "9_AdventPro",            "AdventPro-VariableFont_wdth,wght"),
            new( 10, "10_RubikStorm-Regular",  "RubikStorm-Regular"),
        };
    }
}
