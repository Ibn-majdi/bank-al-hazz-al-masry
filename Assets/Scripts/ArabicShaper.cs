using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace BankAlHazz
{
    /// <summary>
    /// Unity's Text draws characters one by one, left to right. This joins Arabic
    /// letters into their connected shapes and puts a single line into visual
    /// order. Numbers and Latin words inside the line keep their own direction.
    /// </summary>
    public static class ArabicShaper
    {
        // letter -> first presentation form (order: isolated, final, initial, medial), joins on both sides?
        private static readonly Dictionary<char, KeyValuePair<int, bool>> Forms = Build();
        private static readonly Regex LeftToRight = new Regex(
            @"[A-Za-z0-9](?:[A-Za-z0-9 .,:'/&_\-]*[A-Za-z0-9])?", RegexOptions.Compiled);

        private static Dictionary<char, KeyValuePair<int, bool>> Build()
        {
            var d = new Dictionary<char, KeyValuePair<int, bool>>();
            void Add(int letter, int form, bool dual) => d[(char)letter] = new KeyValuePair<int, bool>(form, dual);
            Add(0x622, 0xFE81, false); Add(0x623, 0xFE83, false); Add(0x624, 0xFE85, false);
            Add(0x625, 0xFE87, false); Add(0x626, 0xFE89, true); Add(0x627, 0xFE8D, false);
            Add(0x628, 0xFE8F, true); Add(0x629, 0xFE93, false);
            for (int i = 0; i < 5; i++) Add(0x62A + i, 0xFE95 + 4 * i, true);  // teh .. khah
            for (int i = 0; i < 4; i++) Add(0x62F + i, 0xFEA9 + 2 * i, false); // dal .. zain
            for (int i = 0; i < 8; i++) Add(0x633 + i, 0xFEB1 + 4 * i, true);  // seen .. ghain
            for (int i = 0; i < 7; i++) Add(0x641 + i, 0xFED1 + 4 * i, true);  // feh .. heh
            Add(0x648, 0xFEED, false); Add(0x649, 0xFEEF, false); Add(0x64A, 0xFEF1, true);
            return d;
        }

        public static bool HasArabic(string s)
        {
            foreach (char c in s) if (c >= 0x600 && c <= 0x6FF) return true;
            return false;
        }

        /// <summary>Shape one line. Text without Arabic is returned unchanged.</summary>
        public static string Shape(string line)
        {
            if (string.IsNullOrEmpty(line) || !HasArabic(line)) return line;
            return ToVisualOrder(Join(line));
        }

        private static string Join(string source)
        {
            var clean = new StringBuilder();
            foreach (char c in source) if (c < 0x64B || c > 0x652) clean.Append(c); // drop harakat
            var s = clean.ToString();
            var result = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                KeyValuePair<int, bool> form;
                if (!Forms.TryGetValue(s[i], out form)) { result.Append(s[i]); continue; }
                bool before = i > 0 && JoinsForward(s[i - 1]);

                int lamAlef = s[i] == 0x644 && i + 1 < s.Length ? LamAlef(s[i + 1]) : 0;
                if (lamAlef != 0) { result.Append((char)(lamAlef + (before ? 1 : 0))); i++; continue; }

                bool after = form.Value && i + 1 < s.Length && (Forms.ContainsKey(s[i + 1]) || s[i + 1] == 0x640);
                // Cairo has no separate glyph for isolated forms: the plain letter is that shape.
                if (!before && !after) result.Append(s[i]);
                else result.Append((char)(form.Key + (before ? (after ? 3 : 1) : 2)));
            }
            return result.ToString();
        }

        private static bool JoinsForward(char c)
        {
            KeyValuePair<int, bool> form;
            return c == 0x640 || (Forms.TryGetValue(c, out form) && form.Value);
        }

        private static int LamAlef(char alef) =>
            alef == 0x622 ? 0xFEF5 : alef == 0x623 ? 0xFEF7 : alef == 0x625 ? 0xFEF9 : alef == 0x627 ? 0xFEFB : 0;

        private static string ToVisualOrder(string s)
        {
            var result = new StringBuilder();
            int end = s.Length;
            var runs = LeftToRight.Matches(s);
            for (int r = runs.Count - 1; r >= -1; r--)
            {
                int runEnd = r >= 0 ? runs[r].Index + runs[r].Length : 0;
                for (int i = end - 1; i >= runEnd; i--) result.Append(Mirror(s[i]));
                if (r < 0) break;
                // "25 100" are two numbers read right to left; "Bank 2" is one Latin phrase.
                string run = runs[r].Value;
                if (Regex.IsMatch(run, "[A-Za-z]")) result.Append(run);
                else { var parts = run.Split(' '); System.Array.Reverse(parts); result.Append(string.Join(" ", parts)); }
                end = runs[r].Index;
            }
            return result.ToString();
        }

        private static char Mirror(char c)
        {
            switch (c)
            {
                case '(': return ')'; case ')': return '('; case '[': return ']'; case ']': return '[';
                case '<': return '>'; case '>': return '<'; case '«': return '»'; case '»': return '«';
                default: return c;
            }
        }
    }
}
