using System;
using System.Collections.Generic;
using BH.GameEditor.Raw;
using Newtonsoft.Json;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged.Raw
{
    // Every row owns all three controls and a bind only chooses which shows (a ListView recycles; building
    // per bind flickers and drops focus on a mode change). Four shapes get a real control, the rest is JSON
    // (RawValueCodec). Text fields are `isDelayed`: a half-typed document is not a value.

    /// <summary> The three editing controls a Raw row carries, and the rule picking between them. </summary>
    public static class RawFieldFactory
    {
        public static Toggle CreateToggle()
        {
            var toggle = new Toggle();
            toggle.AddToClassList("toggle1");
            toggle.style.display = DisplayStyle.None;
            toggle.style.flexShrink = 0;
            return toggle;
        }

        public static DropdownField CreateDropdown()
        {
            var dropdown = new DropdownField();
            dropdown.AddToClassList("dropdown1");
            dropdown.style.display = DisplayStyle.None;
            dropdown.style.flexGrow = 1;
            dropdown.style.flexShrink = 1;
            dropdown.style.minWidth = 0;
            return dropdown;
        }

        public static TextField CreateTextField()
        {
            var field = new TextField { isDelayed = true };
            field.AddToClassList("textfield1");
            field.style.display = DisplayStyle.None;
            field.style.flexGrow = 1;
            field.style.flexShrink = 1;
            field.style.minWidth = 0;
            return field;
        }

        /// <summary> Pushes the slot's value into whichever control fits its type, shows that one and
        /// hides the other two. False means the slot has no textual editor at all. </summary>
        public static bool Bind(RawNode node, JsonSerializer serializer,
            Toggle toggle, DropdownField dropdown, TextField field, ref Type boundEnumType)
        {
            if (node == null || !node.IsEditable)
            {
                HideAll(toggle, dropdown, field);
                return false;
            }

            var current = RawValueCodec.ToText(node.Read(), node.DeclaredType, serializer);

            switch (RawValueCodec.ResolveEditor(node.DeclaredType))
            {
                case RawEditorKind.Bool:
                    Show(toggle, dropdown, field, toggle);
                    toggle.SetValueWithoutNotify(bool.TryParse(current, out var flag) && flag);
                    return true;

                case RawEditorKind.Enum:
                {
                    Show(toggle, dropdown, field, dropdown);
                    var type = Nullable.GetUnderlyingType(node.DeclaredType) ?? node.DeclaredType;
                    // Rebuilding the choice list on every bind allocates one List per visible row per
                    // refresh; the enum only changes when the row moves to a different kind of slot.
                    if (boundEnumType != type)
                    {
                        boundEnumType = type;
                        dropdown.choices = new List<string>(Enum.GetNames(type));
                    }
                    dropdown.SetValueWithoutNotify(current);
                    return true;
                }

                default:
                    Show(toggle, dropdown, field, field);
                    field.SetValueWithoutNotify(current);
                    return true;
            }
        }

        public static void HideAll(Toggle toggle, DropdownField dropdown, TextField field)
        {
            toggle.style.display = DisplayStyle.None;
            dropdown.style.display = DisplayStyle.None;
            field.style.display = DisplayStyle.None;
        }

        private static void Show(Toggle toggle, DropdownField dropdown, TextField field, VisualElement wanted)
        {
            toggle.style.display = toggle == wanted ? DisplayStyle.Flex : DisplayStyle.None;
            dropdown.style.display = dropdown == wanted ? DisplayStyle.Flex : DisplayStyle.None;
            field.style.display = field == wanted ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
