using System;
using System.Collections.Generic;
using System.Linq;

namespace BankAlHazz
{
    /// <summary>The decision a match is waiting for.</summary>
    public class Ask
    {
        public Player Player;
        public Func<string, bool> Allows;
        public Func<string> Computer;
        /// <summary>What happens when the time is up.</summary>
        public string Otherwise;
        public int Seconds;
    }

    /// <summary>
    /// A match without a screen: it says whose decision comes next and what they
    /// may choose, and carries it out. The server uses it to judge every request.
    /// It must ask for the same decisions as MatchScreen, in the same order; the
    /// tests play whole matches on the screens and check them here.
    /// </summary>
    public class Referee
    {
        public GameManager Game { get; private set; }
        /// <summary>Null when the match is over.</summary>
        public Ask Now { get; private set; }

        private readonly Board board = new Board();
        private readonly Bank bank = new Bank();
        private readonly Dice dice = new Dice();
        private readonly Auction auction = new Auction();
        private readonly AIManager ai = new AIManager();
        private readonly IEnumerator<Ask> flow;
        private MatchAction act;

        public Referee(MatchPlan plan)
        {
            Game = new GameManager { ExternalTurnControl = true };
            Game.Initialize(board, bank, dice, new LuckDeck(), new CourtDeck(), auction, new Trade());
            ai.Initialize(Game, board, bank);
            var seats = plan.Seats.Select((s, i) => new Player { SeatIndex = i, PlayerId = "seat" + i, IsAI = s.IsAI }).ToList();
            Game.StartMatch(seats, plan.Minutes, plan.BoardSize, plan.Seed);
            PowerCards.Deal(seats, plan.Seats.Select(x => x.Cards).ToList(), plan.Seed + 3);
            flow = Play().GetEnumerator();
            GoOn();
        }

        /// <summary>Carry out a decision of the list. False when it does not belong here.</summary>
        public bool Take(MatchAction action)
        {
            if (Now == null || action.Check != Game.Fingerprint() || !Now.Allows(action.Choice) && action.Choice != MatchAction.AutoBuild) return false;
            act = action;
            Game.SyncClock(action.SecondsLeft, action.LastRound);
            if (action.Seed != 0) dice.SetSeed(action.Seed);
            GoOn();
            return true;
        }

        /// <summary>Make a decision into an entry of the list, with the dice if it needs them.</summary>
        public MatchAction Sign(string choice, int secondsLeft, bool lastRound) => new MatchAction
        {
            Choice = choice, Seed = choice == MatchAction.Roll ? MatchAction.NewSeed() : 0,
            SecondsLeft = secondsLeft, LastRound = lastRound, Check = Game.Fingerprint()
        };

        private void GoOn()
        {
            Now = flow.MoveNext() ? flow.Current : null;
            Game.Events.Clear(); // nobody watches
        }

        // ---- the order of a match ---------------------------------------------------------

        private IEnumerable<Ask> Play()
        {
            while (Game.MatchRunning)
            {
                foreach (var ask in Turn(Game.CurrentPlayer)) yield return ask;
                if (!Game.MatchRunning) yield break;
                Game.EndTurn();
            }
        }

        private IEnumerable<Ask> Turn(Player p)
        {
            while (true)
            {
                while (Game.CanRoll && Game.CurrentPlayer == p)
                {
                    foreach (var ask in Main(p, MatchAction.Roll, MatchAction.Roll)) yield return ask;
                    if (!act.Choice.StartsWith(MatchAction.Card + PowerCards.Steps, StringComparison.Ordinal)) Game.RollDice();
                    if (p.IsBankrupt || !Game.MatchRunning) yield break;
                    var city = board.GetSquare(p.Position).Property;
                    if (city == null || city.IsOwned || p.InJail) continue;
                    int price = Game.PriceFor(p, city);
                    yield return new Ask
                    {
                        Player = p, Otherwise = MatchAction.Pass, Seconds = (int)GameConfig.TurnTimerSeconds,
                        Allows = c => c == MatchAction.Pass || c == MatchAction.Buy && p.CanAfford(price),
                        Computer = () => ai.ShouldBuy(p, city) ? MatchAction.Buy : MatchAction.Pass
                    };
                    if (act.Choice == MatchAction.Buy) Game.TryBuyCurrentProperty();
                }
                foreach (var ask in Main(p, MatchAction.End, MatchAction.AutoBuild)) yield return ask;
                if (act.Choice != MatchAction.Card + PowerCards.RollAgain) break;
            }
            if (act.Choice == MatchAction.AutoBuild) ai.BuildPhase(p);
        }

        private IEnumerable<Ask> Main(Player p, string main, string computer)
        {
            bool done;
            do
            {
                yield return new Ask
                {
                    Player = p, Otherwise = main, Seconds = (int)GameConfig.TurnTimerSeconds,
                    Allows = c => c == main || MayManage(p, c) || MayPlay(c),
                    Computer = () => ai.CardToPlay(p) ?? (computer == MatchAction.AutoBuild ? ai.CityToAuction(p) : null) ?? computer
                };
                char card, what;
                int number;
                bool isCard = MatchAction.IsCard(act.Choice, out card, out number);
                if (isCard) Game.PlayCard(card, number);
                done = !isCard || card == PowerCards.Steps || card == PowerCards.RollAgain;
                if (!MatchAction.IsProperty(act.Choice, out what, out number)) continue;
                done = false;
                var city = board.GetSquare(number).Property;
                if (!MatchAction.IsAuction(what)) Manage(p, city, what);
                else if (Game.StartAuction(p, city, what))
                    foreach (var ask in Bidding(p, city)) yield return ask;
            }
            while (!done);
        }

        private bool MayPlay(string c)
        {
            char card;
            int steps;
            return MatchAction.IsCard(c, out card, out steps) && Game.CanPlayCard(card, steps);
        }

        private bool MayManage(Player p, string c)
        {
            char what;
            int square;
            if (!MatchAction.IsProperty(c, out what, out square) || square >= board.Size) return false;
            var city = board.GetSquare(square).Property;
            if (city == null) return false;
            return MatchAction.IsAuction(what) ? Game.CanAuction(p, city) : city.Owner == p && Game.ActionsOn(city, p).IndexOf(what) >= 0;
        }

        private void Manage(Player p, Property city, char what)
        {
            switch (what)
            {
                case 'h': bank.BuildHouse(p, city); break;
                case 't': bank.BuildHotel(p, city, Game.HousesForHotel); break;
                case 'x': bank.SellHouse(p, city); break;
                case 'm': bank.Mortgage(p, city); break;
                case 'u': bank.Unmortgage(p, city); break;
            }
        }

        private IEnumerable<Ask> Bidding(Player seller, Property city)
        {
            int turn = Game.Players.IndexOf(seller) + 1;
            while (auction.IsRunning)
            {
                var p = Game.Players[turn++ % Game.Players.Count];
                if (!auction.IsBidding(p) || p == auction.CurrentBidder) continue;
                if (!p.CanAfford(auction.CurrentBid + GameConfig.AuctionMinIncrement)) { auction.Pass(p); continue; }
                yield return new Ask
                {
                    Player = p, Otherwise = MatchAction.OutOfAuction, Seconds = (int)GameConfig.AuctionTimerSeconds,
                    Allows = c => c == MatchAction.OutOfAuction || MatchAction.BidStep(c) > 0,
                    Computer = () => ai.BidStep(p, city, auction.CurrentBid)
                };
                int step = MatchAction.BidStep(act.Choice);
                if (step == 0 || !auction.PlaceBid(p, Math.Min(auction.CurrentBid + step, p.Cash))) auction.Pass(p);
            }
        }
    }
}
