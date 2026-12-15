using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BON
{
    public class ColourCodes : MonoBehaviour
    {
        // Shared interface palette. Keep rarity colours below independent of UI styling.
        public static class Interface
        {
            // One tinted black overlay, not two stacked layers. Tint strength never changes opacity.
            public static readonly Color interface_background_tint_colour = new Color32(33, 31, 28, 255); // Warm charcoal #211F1C
            public static Color BackgroundOverlay(float opacity)
            {
                Color colour = Color.Lerp(Color.black, interface_background_tint_colour, .45f);
                colour.a = opacity;
                return colour;
            }
            public static readonly Color HeaderFooterGlass = BackgroundOverlay(.66f);
            public static readonly Color InventoryGlass = BackgroundOverlay(.33f);
            public static readonly Color InventoryListGlass = BackgroundOverlay(.45f);
            public static readonly Color Backdrop = BackgroundOverlay(.76f);
            public static readonly Color Panel = BackgroundOverlay(.80f);
            public static readonly Color PanelStrong = BackgroundOverlay(.94f);
            public static readonly Color Text = new Color(.94f, .91f, .82f);
            public static readonly Color Muted = new Color32(179, 170, 154, 255);
            public static readonly Color Accent = new Color32(198, 164, 97, 255); // Aged brass #C6A461
            public static readonly Color Border = new Color(Accent.r, Accent.g, Accent.b, .42f);
            public static readonly Color Divider = new Color(Accent.r, Accent.g, Accent.b, .16f);
            public static readonly Color Selection = new Color(.27f, .24f, .20f, .68f);
            public static Color EquippedRow => new Color(Accent.r, Accent.g, Accent.b, .30f);
            public static readonly Color RowFocus = new Color32(234, 221, 192, 245);
            public static Color RowFocusInk => interface_background_tint_colour;
            public static Color EquippedRowSelected => Accent;
            public static Color EquippedFrame => new Color(Accent.r, Accent.g, Accent.b, .55f);
            public static readonly Color ToggleIconActive = BackgroundOverlay(1f);
            public static readonly Color Hitpoints = new Color(.78f, .16f, .19f);
            public static readonly Color Mana = new Color(.16f, .44f, .78f);
            public static readonly Color Warning = new Color(.93f, .45f, .28f);
            public static readonly Color ResourceTrack = BackgroundOverlay(.6f);
            public static readonly Color ModalShade = BackgroundOverlay(.75f);
            public static readonly Color Button = interface_background_tint_colour;
            public static readonly Color ButtonHover = new Color(.32f, .28f, .23f);
            public static readonly Color ButtonPressed = BackgroundOverlay(1f);
        }

        private static string item_Poor = "#9d9d9d";        // Grey
        private static string item_Common = "#ffffff";      // White
        private static string item_Uncommon = "#1eff00";    // Green
        private static string item_Rare = "#0070dd";        // Blue
        private static string item_Epic = "#a335ee";        // Purple
        private static string item_Legendary = "#ff8000";   // Orange

        public string GetItemColorPoor()
        {
            return item_Poor;
        }

        public string GetItemColorCommon()
        {
            return item_Common;
        }

        public string GetItemColorUncommon()
        {
            return item_Uncommon;
        }

        public string GetItemColorRare()
        {
            return item_Rare;
        }

        public string GetItemColorEpic()
        {
            return item_Epic;
        }

        public string GetItemColorLegenary()
        {
            return item_Legendary;
        }
    }
}
