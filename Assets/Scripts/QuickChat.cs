using System;
using System.Collections.Generic;
using System.Text;

namespace BankAlHazz
{
    /// <summary>What a character's face shows.</summary>
    public enum Mood { None, Joy, Sad, Gloat, Proud, Angry }

    /// <summary>
    /// What players say to each other. A line is either the number of a ready phrase
    /// (texts are chat_0 .. in Localization) or '=' and a short text typed by a player.
    /// Whatever comes in is cleaned again, whoever sent it.
    /// </summary>
    public static class QuickChat
    {
        public const int MaxLength = 50;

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

        public static string Phrase(int number) => number.ToString();
        public static string Typed(string text) => "=" + Clean(text);

        private static bool IsTyped(string line) => line.Length > 0 && line[0] == '=';

        /// <summary>The words to show.</summary>
        public static string Words(string line) => IsTyped(line) ? line.Substring(1) : Localization.Get("chat_" + line);

        public static Mood MoodOf(string line)
        {
            if (!IsTyped(line)) return Moods[int.Parse(line)];
            return line.Contains("هه") || line.ToLowerInvariant().Contains("haha") ? Mood.Joy : Mood.None;
        }

        /// <summary>The computer's answer; it cannot read, so to typed words it says something that always fits.</summary>
        public static string Answer(string line, int dice)
        {
            int[] any = { 1, 6, 7, 10 };
            return Phrase(IsTyped(line) ? any[dice % any.Length] : Answers[int.Parse(line)]);
        }

        /// <summary>A line on its way: which one of this player's it is, and the line.</summary>
        public static string Encode(int turn, string line) => turn + ":" + line;

        public static bool Decode(string text, out int turn, out string line)
        {
            turn = 0;
            line = null;
            int cut = (text ?? "").IndexOf(':');
            if (cut < 1 || !int.TryParse(text.Substring(0, cut), out turn)) return false;
            string rest = text.Substring(cut + 1);
            int phrase;
            if (IsTyped(rest)) line = Typed(rest.Substring(1));
            else if (int.TryParse(rest, out phrase) && Valid(phrase)) line = Phrase(phrase);
            return line != null && line != "=";
        }

        /// <summary>One line of what the game's font can draw, without insults and phone numbers.</summary>
        public static string Clean(string raw)
        {
            var b = new StringBuilder();
            foreach (char each in raw ?? "")
            {
                char c = each;
                if (c >= 0x660 && c <= 0x669) c = (char)('0' + c - 0x660);
                if (c == '\n' || c == '\r' || c == '\t') c = ' ';
                bool letter = c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c >= 0x621 && c <= 0x63A || c >= 0x641 && c <= 0x64A;
                if (letter || "!?؟،,.-'*".IndexOf(c) >= 0 || c == ' ' && b.Length > 0 && b[b.Length - 1] != ' ') b.Append(c);
            }
            if (b.Length > MaxLength) b.Length = MaxLength;
            HideNumbers(b);
            var words = b.ToString().Trim().Split(' ');
            for (int i = 0; i < words.Length; i++) if (Rude(words[i])) words[i] = "***";
            return string.Join(" ", words);
        }

        /// <summary>Seven digits and more are somebody's phone number, not a price.</summary>
        private static void HideNumbers(StringBuilder b)
        {
            for (int i = 0; i < b.Length; i++)
            {
                if (!char.IsDigit(b[i])) continue;
                int end = i, digits = 0;
                for (int j = i; j < b.Length && (char.IsDigit(b[j]) || b[j] == ' ' || b[j] == '-' || b[j] == '.'); j++)
                    if (char.IsDigit(b[j])) { digits++; end = j; }
                if (digits >= 7) { b.Remove(i, end - i + 1); b.Insert(i, "***"); i += 2; }
                else i = end;
            }
        }

        // Whole words only, so that innocent words that contain one of them stay.
        private static readonly HashSet<string> Insults = new HashSet<string>((
            "كسم كسمك كسمكم كس كسك خول خولات شرموط شرموطه شراميط متناك متناكه منيوك منيوكه نيك انيك انيكك ينيك تتناك زب زبي زبك طيز طيزك عرص معرص " +
            "احا وسخ وسخه قحبه لبوه ديوث " +
            "fuck fucking fucker motherfucker shit bitch asshole cunt dick pussy whore slut nigger nigga faggot bastard").Split(' '));

        private static bool Rude(string word)
        {
            string s = Plain(word);
            foreach (string start in new[] { "", "يا", "ال", "و", "يال" })
                if (s.StartsWith(start, StringComparison.Ordinal) && Insults.Contains(s.Substring(start.Length))) return true;
            return false;
        }

        /// <summary>One spelling for all: no doubled letters, no hamza, no marks inside the word.</summary>
        private static string Plain(string word)
        {
            var b = new StringBuilder();
            foreach (char each in word.ToLowerInvariant())
            {
                char c = each;
                if (!char.IsLetter(c)) continue;
                if (c == 'أ' || c == 'إ' || c == 'آ') c = 'ا';
                if (c == 'ى') c = 'ي';
                if (c == 'ة') c = 'ه';
                if (b.Length > 1 && b[b.Length - 1] == c && b[b.Length - 2] == c) continue; // at most two the same
                b.Append(c);
            }
            string s = b.ToString();
            if (Insults.Contains(s)) return s;
            b.Length = 0;
            foreach (char c in s) if (b.Length == 0 || b[b.Length - 1] != c) b.Append(c);
            return b.ToString();
        }
    }
}
