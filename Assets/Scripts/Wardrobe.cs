namespace BankAlHazz
{
    /// <summary>
    /// How a player dressed a character: four digits for the colour of the top, the
    /// trousers and the hair (or cap), and for the glasses. 0 is as drawn. Looks
    /// only; it never changes the match.
    /// </summary>
    public static class Wardrobe
    {
        /// <summary>The characters. A new one goes last: a phone remembers its choice by place.</summary>
        public static readonly string[] Characters = { "avatar_03_alexandrian", "avatar_04_student", "avatar_01_businessman", "avatar_02_businesswoman", "avatar_05_cairene" };

        public const string Plain = "0000";
        public const int Top = 0, Bottom = 1, Hair = 2, Glasses = 3, Colours = 8, GlassesKinds = 3;
        public static readonly string[] Parts = { "top", "bottom", "hair" };

        private static readonly int[] Cloth = { 0xE2453C, 0x2FA36B, 0xF6F3EC, 0x3A3E49, 0x2C5FD0, 0xF6BC3C, 0x8F55CC, 0xF184AE };
        private static readonly int[] Heads = { 0x9A5732, 0xF0C25A, 0xCB3F3A, 0x8353D6, 0x2F66D8, 0x2FA36B, 0xC9CDD6, 0xF184AE };

        /// <summary>The colour of choice 1 to 8 of a part, as 0xRRGGBB.</summary>
        public static int Colour(int part, int choice) => (part == Hair ? Heads : Cloth)[choice - 1];

        public static int Choices(int part) => part == Glasses ? GlassesKinds : Colours;
        public static int Choice(string outfit, int part) => Clean(outfit)[part] - '0';

        public static string With(string outfit, int part, int choice)
        {
            var c = Clean(outfit).ToCharArray();
            c[part] = (char)('0' + choice);
            return Clean(new string(c));
        }

        /// <summary>The outfit, or the plain one when the text (from another phone) is not one.</summary>
        public static string Clean(string outfit)
        {
            if (outfit == null || outfit.Length != 4) return Plain;
            for (int i = 0; i < 4; i++) if (outfit[i] < '0' || outfit[i] > '0' + Choices(i)) return Plain;
            return outfit;
        }
    }
}
