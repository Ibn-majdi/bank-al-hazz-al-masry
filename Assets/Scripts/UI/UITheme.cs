using UnityEngine;

namespace BankAlHazz.UI
{
    /// <summary>The numbers of VISUAL_BIBLE.md. Change both together.</summary>
    public static class UITheme
    {
        private static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);

        public static readonly Color Primary900 = Hex(0x0C1F52), Primary700 = Hex(0x122E73), Primary600 = Hex(0x1A3FA0),
            Primary200 = Hex(0x6B8EE8), Primary50 = Hex(0xDCE6FF), Gold600 = Hex(0xD99A24), Gold500 = Hex(0xF2B544), Gold200 = Hex(0xFBE2A8),
            Bg = Hex(0xF2F6FC), Surface = Hex(0xFFFFFF), SurfaceAlt = Hex(0xE7EDF7), Ink = Hex(0x16203A), InkMuted = Hex(0x5A6782), Line = Hex(0xCBD6E8),
            Success = Hex(0x2EA86A), Danger = Hex(0xD64545);

        public static readonly Color[] Players = { Hex(0xE8453C), Hex(0x2A86D6), Hex(0x3FA85C), Hex(0xF2B544) };

        public const float H1 = 64, H2 = 48, H3 = 36, Body = 30, Caption = 24;

        /// <summary>A colour of the wardrobe.</summary>
        public static Color Wear(int part, int choice) => Hex(Wardrobe.Colour(part, choice));

        /// <summary>The frame of the board in each city theme.</summary>
        public static Color Board(string theme) =>
            theme == "alexandria" ? Hex(0x1787C4) : theme == "cairo" ? Hex(0x2C2F7C) : theme == "aswan" ? Hex(0xD9682E) : Primary600;

        public static Color BoardSide(string theme)
        {
            Color c = Board(theme);
            return theme == Account.CommonTheme ? Primary900 : new Color(c.r * .6f, c.g * .6f, c.b * .6f);
        }

        /// <summary>Geographic board colours; the enum names are only the classic price tiers.</summary>
        public static Color Group(PropertyGroup g)
        {
            switch (g)
            {
                case PropertyGroup.Brown: return Hex(0x8A5BD6);     // Fayoum, Beni Suef
                case PropertyGroup.LightBlue: return Hex(0xD9A93C); // Minya, Assiut, Sohag
                case PropertyGroup.Pink: return Hex(0x3FA85C);      // Delta
                case PropertyGroup.Orange: return Hex(0x1F9E96);    // Canal cities
                case PropertyGroup.Red: return Hex(0x4FC0E8);       // Alexandria and the coast
                case PropertyGroup.Yellow: return Hex(0xF08A2E);    // Luxor, Aswan, Qena
                case PropertyGroup.Green: return Hex(0xD6453F);     // Sinai and the Red Sea
                case PropertyGroup.DarkBlue: return Primary600;     // Cairo, Giza
                default: return Hex(0x5A6782);                      // transport and utilities
            }
        }
    }
}
