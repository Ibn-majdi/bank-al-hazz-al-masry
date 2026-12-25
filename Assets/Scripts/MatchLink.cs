using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace BankAlHazz
{
    /// <summary>One seat of a match, as agreed before it starts.</summary>
    public class SeatPlan
    {
        public string Id = "", Name = "", Avatar = "", Vehicle = "bicycle", Cards = "", Theme = Account.CommonTheme, Outfit = Wardrobe.Plain; // Cards: helper cards brought along
        public bool IsAI;
    }

    /// <summary>
    /// Everything needed to start the same match on every phone. The deck order
    /// and the first player come from Seed.
    /// </summary>
    public class MatchPlan
    {
        public int BoardSize = 40, Minutes = 30, Seed;
        public readonly List<SeatPlan> Seats = new List<SeatPlan>();

        /// <summary>
        /// One theme for the whole room: that of the first seat (the owner of the room
        /// first) that brought a city theme, or the common one.
        /// </summary>
        public string Theme
        {
            get
            {
                var seat = Seats.Find(s => s.Theme != Account.CommonTheme);
                return seat == null ? Account.CommonTheme : seat.Theme;
            }
        }

        public int SeatOf(string id) => Seats.FindIndex(s => !s.IsAI && s.Id == id);

        public string Encode()
        {
            var b = new StringBuilder(BoardSize + "|" + Minutes + "|" + Seed);
            foreach (var s in Seats)
                b.Append('|').Append(s.IsAI ? "1" : "0").Append(',').Append(Uri.EscapeDataString(s.Id)).Append(',').Append(s.Avatar).Append(',').Append(Uri.EscapeDataString(s.Name)).Append(',').Append(s.Vehicle).Append(',').Append(s.Cards).Append(',').Append(s.Theme).Append(',').Append(s.Outfit);
            return b.ToString();
        }

        /// <summary>Null when the text is not a usable plan (it comes from another phone).</summary>
        public static MatchPlan Decode(string text)
        {
            var parts = (text ?? "").Split('|');
            var plan = new MatchPlan();
            if (parts.Length < 5 || parts.Length > 7 || !int.TryParse(parts[0], out plan.BoardSize) || !int.TryParse(parts[1], out plan.Minutes) || !int.TryParse(parts[2], out plan.Seed)) return null;
            if (plan.BoardSize != 28 && plan.BoardSize != 32 && plan.BoardSize != 40) return null;
            if (plan.Minutes < 15 || plan.Minutes > 60) return null;
            for (int i = 3; i < parts.Length; i++)
            {
                var f = parts[i].Split(',');
                if (f.Length != 8) return null;
                plan.Seats.Add(new SeatPlan { IsAI = f[0] == "1", Id = Uri.UnescapeDataString(f[1]), Avatar = f[2], Name = PlayerName.Clean(Uri.UnescapeDataString(f[3])), Vehicle = Account.Vehicle(f[4]), Cards = PowerCards.Clean(f[5]), Theme = Account.Theme(f[6]), Outfit = Wardrobe.Clean(f[7]) });
            }
            return plan;
        }
    }

    public static class PlayerName
    {
        public const int MaxLength = 12;

        /// <summary>Keep only letters the game's font can draw, so a name never breaks the screen.</summary>
        public static string Clean(string raw)
        {
            var b = new StringBuilder();
            foreach (char c in raw ?? "")
                if (c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c >= 0x621 && c <= 0x63A || c >= 0x641 && c <= 0x64A || c == ' ' && b.Length > 0 && b[b.Length - 1] != ' ')
                    b.Append(c);
            string s = b.ToString();
            if (s.Length > MaxLength) s = s.Substring(0, MaxLength);
            return s.Trim();
        }
    }

    /// <summary>
    /// One decision in a match. Every phone runs the same rules and plays the same
    /// list of decisions, so only these travel. The host alone creates them, and
    /// alone picks the random number behind each roll.
    /// </summary>
    public class MatchAction
    {
        // choices
        public const string Roll = "r", End = "e", Buy = "b", Pass = "p", OutOfAuction = "o", AutoBuild = "a", Card = "k";
        public const string Bid = "+"; // +10, +50, +100
        // property choices are a letter and a square: h12 house, t12 hotel, x12 sell, m12 mortgage, u12 lift mortgage,
        // and an auction that opens at half the price s12, at the price f12, or at one and a half d12
        public const char OpenAtHalf = 's', OpenAtPrice = 'f', OpenHigh = 'd';
        public static bool IsAuction(char what) => what == OpenAtHalf || what == OpenAtPrice || what == OpenHigh;
        private const string PropertyLetters = "htxmusfd";

        /// <summary>How much a bid adds, 0 when it is not one.</summary>
        public static int BidStep(string c) => c == "+10" ? 10 : c == "+50" ? 50 : c == "+100" ? 100 : 0;

        // helper cards are k and the card's letter, then the number of steps for the one that moves: ks, kg4
        public static bool IsCard(string choice, out char card, out int steps)
        {
            card = choice.Length > 1 && choice[0] == 'k' ? choice[1] : ' ';
            steps = choice.Length == 3 ? choice[2] - '0' : 0;
            return PowerCards.All.IndexOf(card) >= 0 && choice.Length == (card == PowerCards.Steps ? 3 : 2);
        }

        /// <summary>A random number nobody can guess; tests replace it to repeat a match.</summary>
        public static Func<int> NewSeed = () => Guid.NewGuid().GetHashCode() & 0xFFFFFF | 1;

        public string Choice;
        public int Seed;          // for rolls
        public int SecondsLeft;   // the host's match clock
        public bool LastRound;
        public int Check;         // fingerprint of the match just before this decision

        public static bool IsProperty(string choice, out char what, out int square)
        {
            what = choice.Length > 1 ? choice[0] : ' ';
            square = -1;
            return PropertyLetters.IndexOf(what) >= 0 && int.TryParse(choice.Substring(1), NumberStyles.None, CultureInfo.InvariantCulture, out square) && square < GameConfig.ClassicBoardSize;
        }

        public string Encode() => Choice + "~" + (Seed == 0 ? "" : Seed.ToString("x")) + "~" + SecondsLeft.ToString("x") + "~" + (LastRound ? "1" : "") + "~" + Check.ToString("x");

        public static MatchAction Decode(string text)
        {
            var f = text.Split('~');
            if (f.Length != 5) return null;
            var a = new MatchAction { Choice = f[0], LastRound = f[3] == "1" };
            if (f[1] != "" && !int.TryParse(f[1], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out a.Seed)) return null;
            if (!int.TryParse(f[2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out a.SecondsLeft)) return null;
            return int.TryParse(f[4], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out a.Check) ? a : null;
        }
    }

    /// <summary>What a match screen needs from the outside, solo or online.</summary>
    public interface IMatchLink
    {
        MatchPlan Plan { get; }
        int MySeat { get; }
        bool Online { get; }
        /// <summary>Does this phone decide? Can change during a match when the host leaves.</summary>
        bool IsHost { get; }
        /// <summary>The player of this seat is gone: the computer plays for them.</summary>
        bool IsAway(int seat);

        int Position { get; }     // decisions already played here
        int Behind { get; }       // decisions known but not yet played
        bool TryNext(out MatchAction action);
        void Rewind();            // play from the first decision again
        bool MustReplay { get; }  // what was played here is not what the room agreed on

        void Commit(MatchAction action);                          // host
        bool TryRequest(int seat, int step, out string choice);   // host: what a player asked for
        void Request(int step, string choice);                    // everyone else
        bool NearlyFull { get; }                                  // host: end the match soon

        /// <summary>Say a line of QuickChat to the others. Not part of the match: it may arrive late or never.</summary>
        void Say(string line);
        bool TryHear(out int seat, out string line);

        string Problem { get; }   // text key to show, or null
        void Leave();
    }

    /// <summary>Solo against the computer: this phone is the host and nothing travels.</summary>
    public class LocalLink : IMatchLink
    {
        private readonly List<MatchAction> log = new List<MatchAction>();

        public LocalLink(MatchPlan plan) { Plan = plan; }

        public MatchPlan Plan { get; private set; }
        public int MySeat => 0;
        public bool Online => false;
        public bool IsHost => true;
        public bool IsAway(int seat) => false;
        public int Position { get; private set; }
        public int Behind => log.Count - Position;
        public bool TryNext(out MatchAction action)
        {
            action = Position < log.Count ? log[Position++] : null;
            return action != null;
        }
        public void Rewind() => Position = 0;
        public bool MustReplay => false;
        public void Commit(MatchAction action) => log.Add(action);
        public bool TryRequest(int seat, int step, out string choice) { choice = null; return false; }
        public void Request(int step, string choice) { }
        public bool NearlyFull => false;
        public void Say(string line) { }
        public bool TryHear(out int seat, out string line) { seat = 0; line = null; return false; }
        public string Problem => null;
        public void Leave() { }
    }
}
