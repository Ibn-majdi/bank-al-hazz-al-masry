using System.Collections.Generic;
using System.Text;

namespace BankAlHazz
{
    /// <summary>
    /// The helper cards. Each kind is one letter, so a hand is a short text that
    /// travels with a seat. One card may be played in a turn.
    /// </summary>
    public static class PowerCards
    {
        public const char Shield = 's', HalfPrice = 'd', DoubleRent = 'x', RollAgain = 'a', Steps = 'g', JailKey = 'k';
        public const string All = "sdxagk";
        /// <summary>Free cards for every seat, and how many a player may add from their own.</summary>
        public const int Dealt = 2, MayBring = 2;

        /// <summary>What a player brings, with everything unknown or too much left out (it may come from another phone).</summary>
        public static string Clean(string cards)
        {
            var b = new StringBuilder();
            foreach (char c in cards ?? "")
                if (All.IndexOf(c) >= 0 && b.Length < MayBring) b.Append(c);
            return b.ToString();
        }

        /// <summary>
        /// Everyone gets the same number of free cards. The computer also adds as many
        /// as the best equipped person brings, so buying cards never beats it by numbers.
        /// </summary>
        public static void Deal(List<Player> players, IList<string> brought, int seed)
        {
            var rng = new System.Random(seed);
            int most = 0;
            foreach (string b in brought) most = System.Math.Max(most, Clean(b).Length);
            for (int i = 0; i < players.Count; i++)
            {
                string own = players[i].IsAI ? "" : Clean(brought[i]), left = All;
                players[i].Cards = "";
                for (int n = Dealt + (players[i].IsAI ? most : 0); n > 0; n--)
                {
                    char c = left[rng.Next(left.Length)];
                    left = left.Replace(c.ToString(), "");
                    players[i].Cards += c;
                }
                players[i].Cards += own;
            }
        }
    }
}
