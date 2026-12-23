using System;

namespace BankAlHazz
{
    /// <summary>What a character's face shows.</summary>
    public enum Mood { None, Joy, Sad, Gloat, Proud, Angry }

    /// <summary>
    /// The ready phrases players say to each other. Only the number of a phrase
    /// travels, so nobody can send anything else. Texts are chat_0 .. in Localization.
    /// </summary>
    public static class QuickChat
    {
        private static readonly Mood[] Moods =
        {
            Mood.Joy, Mood.Joy, Mood.Joy, Mood.Joy,       // hello, good luck, well played, congratulations
            Mood.Gloat, Mood.Gloat, Mood.Proud, Mood.Proud, // you earned that, pay up, I rule here, too easy
            Mood.Sad, Mood.Sad, Mood.Angry, Mood.Angry    // not fair, my luck, hurry, I will be back
        };
        // what the computer answers to each
        private static readonly int[] Answers = { 0, 1, 6, 3, 8, 9, 7, 11, 4, 1, 7, 5 };

        public static int Count => Moods.Length;
        public static bool Valid(int phrase) => phrase >= 0 && phrase < Count;
        public static Mood MoodOf(int phrase) => Moods[phrase];
        public static int Answer(int phrase) => Answers[phrase];

        /// <summary>A phrase on its way: which one of this player's it is, and its number.</summary>
        public static string Encode(int turn, int phrase) => turn + ":" + phrase;

        public static bool Decode(string text, out int turn, out int phrase)
        {
            turn = phrase = 0;
            var f = (text ?? "").Split(':');
            return f.Length == 2 && int.TryParse(f[0], out turn) && int.TryParse(f[1], out phrase) && Valid(phrase);
        }
    }
}
