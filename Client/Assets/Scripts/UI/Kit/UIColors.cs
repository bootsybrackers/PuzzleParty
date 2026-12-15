using UnityEngine;

namespace PuzzleParty.UI.Kit
{
    /// <summary>
    /// Colour palette of the UI redesign (design/screens). Values are copied from the mockups.
    /// Gradients, bevels and shadows are baked into the kit sprites (design/kit), so this only
    /// holds the flat colours that text and plain images need.
    /// </summary>
    public static class UIColors
    {
        // Outlines, strokes, shadows and most dark text.
        public static readonly Color Navy = Hex("17325C");
        public static readonly Color NavyDark = Hex("0E2240");
        public static readonly Color TextMuted = Hex("3A5478");
        public static readonly Color TextSubtle = Hex("5F7088");

        public static readonly Color White = Color.white;
        public static readonly Color Sky = Hex("8FC6EA");        // screen background behind the map art
        public static readonly Color Yellow = Hex("FFC83D");
        public static readonly Color Green = Hex("3DDC6A");
        public static readonly Color Red = Hex("FF6F6F");
        public static readonly Color Blue = Hex("2FA4E7");
        public static readonly Color PostcardInk = Hex("2A3A8C");  // handwriting on postcards
        public static readonly Color PostcardPaper = Hex("FFFDF6");

        // Locked / empty states.
        public static readonly Color LockedGrey = Hex("9AACC0");
        public static readonly Color LockedFill = Hex("EEF3F8");
        public static readonly Color Divider = Hex("DCE4EE");

        // Departures board (split-flap display).
        public static readonly Color BoardScreen = Hex("0D0F12");
        public static readonly Color BoardRow = Hex("16181C");
        public static readonly Color BoardDivider = Hex("2A2D33");
        public static readonly Color BoardLabel = Hex("8A909C");
        public static readonly Color BoardText = Hex("E6E8EC");
        public static readonly Color BoardLanded = Hex("4BE36A");
        public static readonly Color BoardBoarding = Hex("FFC83D");
        public static readonly Color BoardOff = Hex("3A3E46");

        public static Color Hex(string rgb)
        {
            ColorUtility.TryParseHtmlString("#" + rgb, out Color c);
            return c;
        }
    }
}
