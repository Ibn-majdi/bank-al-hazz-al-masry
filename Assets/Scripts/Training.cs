using System;
using System.Collections.Generic;

namespace BankAlHazz
{
    /// <summary>One decision of the guided lesson: what is taught when it is mine, or what the computer does.</summary>
    public class Lesson
    {
        /// <summary>The choice that is asked for; MatchAction.Bid accepts any bid.</summary>
        public string Choice;
        /// <summary>Text key of the explanation, null for a decision of the computer.</summary>
        public string Text;
        /// <summary>Names of the buttons on the way to the choice, the last one last.</summary>
        public string[] Targets = new string[0];
        public int Die1, Die2;
        /// <summary>Before this lesson the Bank completes the houses of the first two cities.</summary>
        public bool Houses;
        public bool Mine => Text != null;
    }

    /// <summary>
    /// The training match. First a lesson with fixed dice that goes once through every
    /// decision of the game; after it the player goes on freely, with cities and money
    /// to try things. Nothing here has a clock, and nothing touches the account.
    /// </summary>
    public class Training
    {
        public const int BoardSize = 28, Minutes = 60, FreeCash = 5000;
        /// <summary>The player starts, the first court card is a fine and the first luck card a prize (see TrainingTests).</summary>
        public const int Seed = 1;
        /// <summary>The colour groups the player builds on: the first in the lesson, both when playing freely.</summary>
        public static readonly PropertyGroup[] Groups = { PropertyGroup.Brown, PropertyGroup.Yellow };

        private static Lesson Me(string choice, string text, params string[] targets) => new Lesson { Choice = choice, Text = text, Targets = targets };
        private static Lesson Throw(string text, int a, int b) => new Lesson { Choice = MatchAction.Roll, Text = text, Targets = new[] { "do-" + MatchAction.Roll }, Die1 = a, Die2 = b };
        private static Lesson End(string text) => Me(MatchAction.End, text, "do-" + MatchAction.End);
        private static Lesson It(string choice, int a = 0, int b = 0) => new Lesson { Choice = choice, Die1 = a, Die2 = b };
        /// <summary>Something done to a city: my cities, the city, the button.</summary>
        private static Lesson City(char what, int square, string name, string text) => Me(what.ToString() + square, text, "my-cities", "city-" + name, "do-" + what + "-" + name);

        private const string First = "Fayoum", Second = "Beni Suef", Third = "Luxor";

        private readonly List<Lesson> lessons = new List<Lesson>
        {
            Throw("tr_roll", 1, 2),                              // to Beni Suef
            Me(MatchAction.Buy, "tr_buy", "do-b"),
            End("tr_end"),
            It(MatchAction.Card + PowerCards.Steps + 1),          // to Fayoum, which it buys and offers
            It(MatchAction.Buy),
            It(MatchAction.OpenAtHalf + "1"),
            Me(MatchAction.Bid, "tr_auction", "bid-10"),       // nobody else is there to bid
            It(MatchAction.End),
            City('h', 1, First, "tr_house"),
            City('h', 3, Second, "tr_even"),
            new Lesson { Choice = "t1", Text = "tr_hotel", Targets = new[] { "my-cities", "city-" + First, "do-t-" + First }, Houses = true },
            Throw("tr_court", 3, 5),                             // to the court
            End("tr_fined"),
            It(MatchAction.Card + PowerCards.Steps + 2),          // to Beni Suef: it pays rent
            It(MatchAction.End),
            Me(MatchAction.Card + PowerCards.Steps + 1, "tr_card", "my-cards", "use-g", "step-1"), // to Luxor
            Me(MatchAction.Buy, "tr_buy_more", "do-b"),
            City('m', 12, Third, "tr_mortgage"),
            City('u', 12, Third, "tr_lift"),
            Me(MatchAction.OpenAtPrice + "12", "tr_offer", "my-cities", "city-" + Third, "do-" + MatchAction.OpenAtHalf + "-" + Third, "open-" + MatchAction.OpenAtPrice),
            It(MatchAction.Bid + 10),
            City('x', 3, Second, "tr_sell"),
            End("tr_end_two"),
            It(MatchAction.Roll, 1, 3),                          // to jail
            It(MatchAction.End),
            Throw("tr_jail", 1, 1),                              // a double, to the free parking
            Throw("tr_double", 3, 4),                            // to the airport lounge
            End("tr_lounge"),                                    // the computer misses its turn
            Throw("tr_luck", 1, 2),                              // to a luck card
            End("tr_last"),
        };

        private int at;

        public int Count => lessons.FindAll(x => x.Mine).Count;
        /// <summary>Which of my lessons this is, from 1.</summary>
        public int Number => lessons.GetRange(0, Math.Min(at + 1, lessons.Count)).FindAll(x => x.Mine).Count;
        public Lesson Now => at < lessons.Count ? lessons[at] : null;
        /// <summary>The lesson is over and the player has not been told yet.</summary>
        public bool JustFinished { get; private set; }

        /// <summary>May this choice be made now? After the lesson everything goes.</summary>
        public bool Accepts(string choice) => Now == null || Now.Mine && (choice == Now.Choice || Now.Choice == MatchAction.Bid && choice.StartsWith(MatchAction.Bid, StringComparison.Ordinal));

        /// <summary>The number that makes the dice fall as the lesson needs, 0 to leave them to luck.</summary>
        public int DiceSeed()
        {
            if (Now == null || Now.Die1 == 0) return 0;
            for (int seed = 1; ; seed++)
            {
                var rng = new Random(seed);
                if (rng.Next(1, 7) == Now.Die1 && rng.Next(1, 7) == Now.Die2) return seed;
            }
        }

        public void Next()
        {
            if (Now == null) return;
            JustFinished = ++at == lessons.Count;
        }

        /// <summary>Both hands for the lesson.</summary>
        public void Deal(Player me, Player computer)
        {
            me.Cards = PowerCards.All;
            computer.Cards = "" + PowerCards.Steps + PowerCards.Steps;
        }

        /// <summary>A present from the Bank before the hotel. Returns true when houses appeared.</summary>
        public bool GiveHouses(Player me, Board board, Bank bank, int each)
        {
            if (Now == null || !Now.Houses) return false;
            Now.Houses = false;
            foreach (var p in board.PropertiesInGroup(Groups[0]))
            {
                bank.HousesRemaining -= each - p.Houses;
                p.Houses = each;
            }
            return true;
        }

        /// <summary>Leave the lesson, at its end or before it, with everything needed to try the game.</summary>
        public void Free(Player me, Player computer, Board board)
        {
            at = lessons.Count;
            JustFinished = false;
            foreach (var group in Groups)
                foreach (var p in board.PropertiesInGroup(group))
                {
                    if (p.Owner == me) continue;
                    if (p.Owner != null) p.Owner.Properties.Remove(p);
                    p.Owner = me;
                    me.Properties.Add(p);
                }
            me.Cash = Math.Max(me.Cash, FreeCash);
            computer.Cash = Math.Max(computer.Cash, FreeCash / 2);
            me.Cards = PowerCards.All;
        }
    }

    /// <summary>The link of a training match: like any match against the computer, with a teacher.</summary>
    public class TrainingLink : LocalLink
    {
        public readonly Training Training = new Training();
        public TrainingLink(MatchPlan plan) : base(plan) { }
    }
}
