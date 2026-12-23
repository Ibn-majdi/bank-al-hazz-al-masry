using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace BankAlHazz
{
    /// <summary>
    /// Small JSON reader and writer: objects are Dictionary&lt;string, object&gt;,
    /// arrays List&lt;object&gt;, numbers double. (Unity's JsonUtility has no dictionaries.)
    /// </summary>
    public static class MiniJson
    {
        public static object Parse(string text)
        {
            int i = 0;
            try
            {
                object v = Value(text, ref i, 0);
                Space(text, ref i);
                return i == text.Length ? v : null;
            }
            catch (FormatException) { return null; }
            catch (IndexOutOfRangeException) { return null; }
            catch (ArgumentOutOfRangeException) { return null; }
            catch (NullReferenceException) { return null; }
        }

        /// <summary>Follow keys through nested objects; null if any step is missing.</summary>
        public static object At(object node, params string[] path)
        {
            foreach (string key in path)
            {
                var d = node as Dictionary<string, object>;
                if (d == null || !d.TryGetValue(key, out node)) return null;
            }
            return node;
        }

        private static void Space(string s, ref int i) { while (i < s.Length && s[i] <= ' ') i++; }

        private static object Value(string s, ref int i, int depth)
        {
            if (depth > 40) throw new FormatException();
            Space(s, ref i);
            char c = s[i];
            if (c == '{')
            {
                var d = new Dictionary<string, object>();
                i++; Space(s, ref i);
                if (s[i] == '}') { i++; return d; }
                while (true)
                {
                    Space(s, ref i);
                    string key = Text(s, ref i);
                    Space(s, ref i);
                    if (s[i++] != ':') throw new FormatException();
                    d[key] = Value(s, ref i, depth + 1);
                    Space(s, ref i);
                    char end = s[i++];
                    if (end == '}') return d;
                    if (end != ',') throw new FormatException();
                }
            }
            if (c == '[')
            {
                var l = new List<object>();
                i++; Space(s, ref i);
                if (s[i] == ']') { i++; return l; }
                while (true)
                {
                    l.Add(Value(s, ref i, depth + 1));
                    Space(s, ref i);
                    char end = s[i++];
                    if (end == ']') return l;
                    if (end != ',') throw new FormatException();
                }
            }
            if (c == '"') return Text(s, ref i);
            int start = i;
            while (i < s.Length && ",]} \n\r\t".IndexOf(s[i]) < 0) i++;
            string word = s.Substring(start, i - start);
            if (word == "true") return true;
            if (word == "false") return false;
            if (word == "null") return null;
            return double.Parse(word, NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        private static string Text(string s, ref int i)
        {
            if (s[i++] != '"') throw new FormatException();
            var b = new StringBuilder();
            while (true)
            {
                char c = s[i++];
                if (c == '"') return b.ToString();
                if (c != '\\') { b.Append(c); continue; }
                c = s[i++];
                switch (c)
                {
                    case 'n': b.Append('\n'); break;
                    case 't': b.Append('\t'); break;
                    case 'r': b.Append('\r'); break;
                    case 'b': b.Append('\b'); break;
                    case 'f': b.Append('\f'); break;
                    case 'u': b.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture)); i += 4; break;
                    default: b.Append(c); break;
                }
            }
        }

        public static string Write(object v)
        {
            var b = new StringBuilder();
            Write(b, v);
            return b.ToString();
        }

        private static void Write(StringBuilder b, object v)
        {
            if (v == null) b.Append("null");
            else if (v is string) Quote(b, (string)v);
            else if (v is bool) b.Append((bool)v ? "true" : "false");
            else if (v is Dictionary<string, object>)
            {
                b.Append('{');
                bool first = true;
                foreach (var pair in (Dictionary<string, object>)v)
                {
                    if (!first) b.Append(',');
                    first = false;
                    Quote(b, pair.Key);
                    b.Append(':');
                    Write(b, pair.Value);
                }
                b.Append('}');
            }
            else if (v is List<object>)
            {
                b.Append('[');
                var l = (List<object>)v;
                for (int i = 0; i < l.Count; i++) { if (i > 0) b.Append(','); Write(b, l[i]); }
                b.Append(']');
            }
            else b.Append(Convert.ToString(v, CultureInfo.InvariantCulture));
        }

        private static void Quote(StringBuilder b, string s)
        {
            b.Append('"');
            foreach (char c in s)
                if (c == '"' || c == '\\') b.Append('\\').Append(c);
                else if (c < ' ') b.Append("\\u").Append(((int)c).ToString("x4"));
                else b.Append(c);
            b.Append('"');
        }
    }
}
