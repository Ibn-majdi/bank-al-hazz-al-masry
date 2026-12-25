using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace BankAlHazz
{
    /// <summary>
    /// Owns the match: turn loop, match timer, turn timer, jail, rent,
    /// bankruptcy and the win condition. The GameManager is the only
    /// authority that moves players, charges rent and ends the match.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Board board;
        [SerializeField] private Bank bank;
        [SerializeField] private Dice dice;
        [SerializeField] private LuckDeck luckDeck;
        [SerializeField] private CourtDeck courtDeck;
        [SerializeField] private Auction auction;
        [SerializeField] private Trade trade;

        [Header("Match setup")]
        public GameMode Mode = GameMode.SoloVsAI;
        public int MatchLengthMinutes = 30;
        public int BoardSize = GameConfig.ClassicBoardSize;

        public List<Player> Players { get; private set; } = new List<Player>();
        public Player CurrentPlayer { get; private set; }
        public bool MatchRunning { get; private set; }
        public bool MatchOver { get; private set; }
        public Player Winner { get; private set; }

        public float MatchTimeRemaining { get; private set; }
        public float TurnTimeRemaining { get; private set; }

        private int currentPlayerIndex;
        private MatchRuleset ruleset;
        private bool turnRolled; // has the current player rolled this turn?
        private bool cardPlayed; // one helper card in a turn

        public MatchRuleset Ruleset => ruleset;

        /// <summary>Everything that happened, in order, for the UI to replay and remove.</summary>
        public readonly Queue<GameEvent> Events = new Queue<GameEvent>();

        /// <summary>
        /// True when the UI drives the turn: the clocks still run, but the UI acts
        /// on a timeout itself, so nothing happens in the middle of an animation.
        /// </summary>
        public bool ExternalTurnControl;

        /// <summary>With ExternalTurnControl: set the clock, and say whether this is the last round.</summary>
        public void SyncClock(float secondsLeft, bool lastRound)
        {
            MatchTimeRemaining = secondsLeft;
            TimeExpired = lastRound;
        }

        /// <summary>A number that is the same on every phone while their matches agree.</summary>
        public int Fingerprint()
        {
            unchecked
            {
                int h = 17;
                foreach (var p in Players) h = ((h * 31 + p.SeatIndex) * 31 + p.Cash) * 31 + p.Position + (p.InJail ? 97 : 0) + CardsOf(p) * 389;
                foreach (var sq in board.Squares)
                    if (sq.Property != null && sq.Property.Owner != null)
                        h = (h * 31 + sq.Index) * 31 + sq.Property.Owner.SeatIndex * 16 + sq.Property.Houses + (sq.Property.HasHotel ? 8 : 0) + (sq.Property.IsMortgaged ? 128 : 0);
                return (h ^ h >> 12 ^ h >> 22) & 0xFFF;
            }
        }

        private static int CardsOf(Player p)
        {
            int h = (p.Shielded ? 1 : 0) + (p.BuysAtHalf ? 2 : 0) + (p.EarnsDouble ? 4 : 0);
            foreach (char c in p.Cards) h = unchecked(h * 31 + c);
            return h;
        }

        /// <summary>The match clock ran out; the match ends when this round does.</summary>
        public bool TimeExpired { get; private set; }

        /// <summary>May the current player roll now? True again after a double.</summary>
        public bool CanRoll => MatchRunning && !turnRolled && !CurrentPlayer.IsBankrupt;

        private int turnsThisRound;

        public float TurnTimerSeconds => GameConfig.TurnTimerSeconds;

        /// <summary>With ExternalTurnControl: is somebody choosing now? Dice, driving and paying cost no time.</summary>
        public bool TurnClockRunning;
        /// <summary>Training has no clocks at all.</summary>
        public bool ClocksStopped;

        public int HousesForHotel =>
            (ruleset == MatchRuleset.Quick15 || ruleset == MatchRuleset.Short30)
                ? GameConfig.HousesForHotelQuick
                : GameConfig.HousesForHotelClassic;

        // ---- Setup -------------------------------------------------------

        /// <summary>
        /// Wire the match up explicitly, without a Unity scene. Used by tests
        /// and, later, by the authoritative host, which owns the true state and
        /// has no Inspector to drag references into.
        /// </summary>
        public void Initialize(Board boardToUse, Bank bankToUse, Dice diceToUse,
            LuckDeck luck, CourtDeck court, Auction auctionToUse, Trade tradeToUse)
        {
            board = boardToUse;
            bank = bankToUse;
            dice = diceToUse;
            luckDeck = luck;
            courtDeck = court;
            auction = auctionToUse;
            trade = tradeToUse;
            bank.Initialize(boardToUse);
        }

        /// <summary>
        /// Online every phone starts the same match, so the seed fixes the first
        /// player and the order of both decks.
        /// </summary>
        public void StartMatch(List<Player> players, int matchLengthMinutes, int boardSize, int seed)
        {
            luckDeck.Reset(seed);
            courtDeck.Reset(seed + 1);
            StartMatch(players, matchLengthMinutes, boardSize);
            currentPlayerIndex = new System.Random(seed + 2).Next(Players.Count);
            CurrentPlayer = Players[currentPlayerIndex];
        }

        public void StartMatch(List<Player> players, int matchLengthMinutes, int boardSize)
        {
            Players = players.Where(p => !p.IsBankerSeat).ToList();
            MatchLengthMinutes = matchLengthMinutes;
            BoardSize = boardSize;

            board.Build(boardSize);
            ruleset = RulesetForLength(matchLengthMinutes);
            MatchTimeRemaining = matchLengthMinutes * 60f;
            MatchRunning = true;
            MatchOver = false;
            Winner = null;
            TimeExpired = false;
            turnsThisRound = 0;
            Events.Clear();

            foreach (var p in Players)
            {
                p.Cash = GameConfig.StartingCash; // the same on every board size
                p.Position = 0;
            }

            // Random starting player (no first-player edge at 2p, but fair).
            currentPlayerIndex = Random.Range(0, Players.Count);
            CurrentPlayer = Players[currentPlayerIndex];
            BeginTurn();
        }

        public static MatchRuleset RulesetForLength(int minutes)
        {
            switch (minutes)
            {
                case 15: return MatchRuleset.Quick15;
                case 30: return MatchRuleset.Short30;
                case 45: return MatchRuleset.Standard45;
                default: return MatchRuleset.Classic60;
            }
        }

        // ---- Turn loop ---------------------------------------------------

        private void BeginTurn()
        {
            turnRolled = false;
            cardPlayed = false;
            offeredThisTurn.Clear();
            TurnTimeRemaining = TurnTimerSeconds;
        }

        /// <summary>Give the current player a full turn clock (the UI calls this when it hands over control).</summary>
        public void RestartTurnClock() => TurnTimeRemaining = TurnTimerSeconds;
        /// <summary>Put the turn clock at a time, to go on after an auction or to add a little.</summary>
        public void SetTurnClock(float seconds) => TurnTimeRemaining = seconds;

        private void Update()
        {
            if (!MatchRunning || MatchOver || ClocksStopped) return;

            MatchTimeRemaining -= Time.deltaTime;
            if (!ExternalTurnControl || TurnClockRunning) TurnTimeRemaining -= Time.deltaTime;

            if (MatchTimeRemaining <= 0f)
            {
                MatchTimeRemaining = 0f;
                if (!ExternalTurnControl) { EndMatchByTime(); return; } // else SyncClock closes the round
            }
            if (ExternalTurnControl) return;

            if (TurnTimeRemaining <= 0f)
            {
                // Timeout never buys, builds or accepts a trade:
                // auto-roll if not rolled, otherwise end the turn.
                if (!turnRolled) RollDice();
                else EndTurn();
            }
        }

        /// <summary>Roll the dice for the current player and resolve the move.</summary>
        public void RollDice()
        {
            if (!MatchRunning || turnRolled) return;
            turnRolled = true;

            bool thirdDoubles = dice.Roll();
            Events.Enqueue(new GameEvent { Kind = GameEventKind.Dice, Player = CurrentPlayer, Die1 = dice.Die1, Die2 = dice.Die2 });

            if (thirdDoubles)
            {
                SendToJail(CurrentPlayer);
                return;
            }

            bool rolledDoubles = dice.IsDoubles;
            MoveCurrentPlayer(dice.Total);

            // Doubles grant another roll, unless the move ended in Jail or in
            // bankruptcy. RollDice never ends the turn: the player may still
            // buy, build or mortgage first, then EndTurn is called.
            if (rolledDoubles && !CurrentPlayer.InJail && !CurrentPlayer.IsBankrupt) turnRolled = false;
            if (!ExternalTurnControl) TurnTimeRemaining = TurnTimerSeconds;
        }

        /// <summary>What an owner can do with a property now, a letter for each choice.</summary>
        public string ActionsOn(Property p, Player owner)
        {
            string can = "", reason;
            if (bank.CanBuildHotel(owner, p, HousesForHotel, out reason)) can += "t";
            else if (bank.CanBuildHouse(owner, p, out reason)) can += "h";
            if (p.Houses > 0 || p.HasHotel) can += "x";
            if (!p.IsMortgaged && (!p.IsStreet || GroupHasNoBuildings(p.Group))) can += "m";
            if (CanAuction(owner, p)) can += MatchAction.OpenAtHalf;
            if (p.IsMortgaged && owner.CanAfford(p.UnmortgageCost)) can += "u";
            return can;
        }

        // ---- Helper cards ------------------------------------------------

        /// <summary>May the current player play this card now? Steps are only for the card that moves.</summary>
        public bool CanPlayCard(char card, int steps = 0)
        {
            var p = CurrentPlayer;
            if (!MatchRunning || cardPlayed || p.IsBankrupt || p.Cards.IndexOf(card) < 0) return false;
            switch (card)
            {
                case PowerCards.Shield: return !p.Shielded;
                case PowerCards.HalfPrice: return !p.BuysAtHalf;
                case PowerCards.DoubleRent: return !p.EarnsDouble;
                case PowerCards.RollAgain: return turnRolled && !p.InJail;
                case PowerCards.Steps: return !turnRolled && !p.InJail && steps >= 1 && steps <= 6;
                case PowerCards.JailKey: return p.InJail;
                default: return false;
            }
        }

        public bool PlayCard(char card, int steps = 0)
        {
            if (!CanPlayCard(card, steps)) return false;
            var p = CurrentPlayer;
            cardPlayed = true;
            p.Cards = p.Cards.Remove(p.Cards.IndexOf(card), 1);
            switch (card)
            {
                case PowerCards.Shield: p.Shielded = true; break;
                case PowerCards.HalfPrice: p.BuysAtHalf = true; break;
                case PowerCards.DoubleRent: p.EarnsDouble = true; break;
                case PowerCards.RollAgain: turnRolled = false; break;
                case PowerCards.JailKey: p.InJail = false; break;
                case PowerCards.Steps:
                    dice.EndTurn(); // doubles before this do not count any more
                    turnRolled = true;
                    MoveCurrentPlayer(steps);
                    break;
            }
            return true;
        }

        private void LogPower(Player player, char card, int amount) =>
            Events.Enqueue(new GameEvent { Kind = GameEventKind.Power, Player = player, Power = card, Amount = amount });

        /// <summary>What this player would pay the Bank for a property they stand on.</summary>
        public int PriceFor(Player player, Property property) => player.BuysAtHalf ? (property.Price + 1) / 2 : property.Price;

        private void MoveCurrentPlayer(int steps)
        {
            int from = CurrentPlayer.Position;
            bool passedGo = CurrentPlayer.Move(steps, board.Size);
            LogMove(CurrentPlayer, from, false);
            if (passedGo) PaySalary(CurrentPlayer);
            ResolveLanding(CurrentPlayer, board.GetSquare(CurrentPlayer.Position), steps);
        }

        private void LogMove(Player player, int from, bool backwards) =>
            Events.Enqueue(new GameEvent { Kind = GameEventKind.Move, Player = player, From = from, To = player.Position, Backwards = backwards });

        private void LogMoney(Player payer, Player receiver, int amount) =>
            Events.Enqueue(new GameEvent { Kind = GameEventKind.Money, Player = payer, Other = receiver, Amount = amount });

        private void PaySalary(Player player)
        {
            bank.PayGoSalary(player);
            LogMoney(null, player, GameConfig.GoSalary);
        }

        private void Collect(Player player, int amount)
        {
            player.Receive(amount);
            LogMoney(null, player, amount);
        }

        private void ResolveLanding(Player player, BoardSquare square, int diceTotal)
        {
            switch (square.Type)
            {
                case SquareType.Street:
                case SquareType.Transport:
                case SquareType.Utility:
                    ResolvePropertyLanding(player, square.Property, diceTotal);
                    break;
                case SquareType.Luck:
                    DrawCard(player, true);
                    break;
                case SquareType.Court:
                    DrawCard(player, false);
                    break;
                case SquareType.IncomeTax:
                    Charge(player, GameConfig.IncomeTax, null);
                    break;
                case SquareType.LuxuryTax:
                    Charge(player, GameConfig.LuxuryTax, null);
                    break;
                case SquareType.Gift:
                    Collect(player, GameConfig.GiftSquare);
                    break;
                case SquareType.Lounge:
                    Collect(player, GameConfig.LoungeBonus);
                    break;
                case SquareType.Jail:
                    SendToJail(player);
                    break;
                default:
                    break; // GO, Free Parking: nothing happens
            }
        }

        private void ResolvePropertyLanding(Player player, Property property, int diceTotal)
        {
            if (!property.IsOwned)
            {
                // The UI offers to buy it (TryBuyCurrentProperty) or to skip it.
                return;
            }
            if (property.Owner == player) return;
            int rent = property.CurrentRent(
                property.Owner.TransportsOwned,
                property.Owner.UtilitiesOwned,
                diceTotal,
                property.Owner.OwnsFullSet(board, property.Group));
            if (rent <= 0) return;
            if (player.Shielded)
            {
                player.Shielded = false;
                LogPower(player, PowerCards.Shield, rent);
                return;
            }
            if (property.Owner.EarnsDouble)
            {
                property.Owner.EarnsDouble = false;
                rent *= 2;
                LogPower(property.Owner, PowerCards.DoubleRent, rent);
            }
            Charge(player, rent, property.Owner);
        }

        /// <summary>Buy the property the current player just landed on.</summary>
        public bool TryBuyCurrentProperty()
        {
            var sq = board.GetSquare(CurrentPlayer.Position);
            if (sq.Property == null || sq.Property.IsOwned) return false;
            int price = PriceFor(CurrentPlayer, sq.Property);
            if (!CurrentPlayer.CanAfford(price)) return false;
            CurrentPlayer.BuyProperty(sq.Property, price);
            CurrentPlayer.BuysAtHalf = false;
            return true;
        }

        // ---- Auctions of the player's own property ---------------------------

        private readonly HashSet<Property> offeredThisTurn = new HashSet<Property>();

        /// <summary>
        /// The current player may put up an unmortgaged property without buildings in
        /// its group, once in a turn.
        /// </summary>
        public bool CanAuction(Player owner, Property city) =>
            MatchRunning && owner == CurrentPlayer && city.Owner == owner && !city.IsMortgaged && Players.Count > 1
            && !offeredThisTurn.Contains(city) && (!city.IsStreet || GroupHasNoBuildings(city.Group));

        /// <summary>The opening prices a seller chooses from: half the printed price, all of it, or half as much again.</summary>
        public static int OpeningPrice(Property city, char how) =>
            how == MatchAction.OpenAtHalf ? city.MortgageValue : how == MatchAction.OpenAtPrice ? city.Price : city.Price * 3 / 2;

        public bool StartAuction(Player owner, Property city, char how)
        {
            if (!CanAuction(owner, city)) return false;
            offeredThisTurn.Add(city);
            auction.StartAuction(city, owner, Players, OpeningPrice(city, how));
            return true;
        }

        // ---- Jail ----------------------------------------------------------

        /// <summary>The turn is over, and the player's next one is missed. See EndTurn.</summary>
        public void SendToJail(Player player)
        {
            player.Position = board.JailIndex;
            player.InJail = true;
            dice.EndTurn();
            Events.Enqueue(new GameEvent { Kind = GameEventKind.Jailed, Player = player, To = player.Position });
        }

        // ---- Cards ---------------------------------------------------------

        private void DrawCard(Player player, bool luck)
        {
            var card = luck ? luckDeck.Draw() : courtDeck.Draw();
            Events.Enqueue(new GameEvent { Kind = GameEventKind.Card, Player = player, IsLuck = luck, TextAr = card.TextAr, TextEn = card.TextEn });
            switch (card.Effect)
            {
                case CardEffect.Collect:
                    Collect(player, card.Amount);
                    break;
                case CardEffect.CollectFromEach:
                    foreach (var other in new List<Player>(Players))
                        if (other != player) Charge(other, card.Amount, player);
                    break;
                case CardEffect.AdvanceToGo:
                    int from = player.Position;
                    player.Position = board.GoIndex;
                    LogMove(player, from, false);
                    PaySalary(player);
                    break;
                case CardEffect.Pay:
                    Charge(player, card.Amount, null);
                    break;
                case CardEffect.PayEach:
                    // Through Charge, so nobody is left with negative cash.
                    foreach (var other in new List<Player>(Players))
                        if (other != player && !Charge(player, card.Amount, other)) break;
                    break;
                case CardEffect.Repairs:
                    Charge(player, RepairCost(player, card.Amount, card.PerHotel), null);
                    break;
                case CardEffect.GoToJail:
                    SendToJail(player);
                    break;
            }
        }

        private int RepairCost(Player player, int perHouse, int perHotel)
        {
            int cost = 0;
            foreach (var p in player.Properties)
            {
                cost += p.Houses * perHouse;
                if (p.HasHotel) cost += perHotel;
            }
            return cost;
        }

        // ---- Money, debt and bankruptcy ------------------------------------

        /// <summary>
        /// Charge a player. If they cannot pay, they must raise cash (sell
        /// buildings / mortgage / trade); if they still cannot, they go bankrupt.
        /// Returns false if the player went bankrupt.
        /// </summary>
        public bool Charge(Player debtor, int amount, Player creditor)
        {
            if (amount <= 0) return true;
            if (debtor.CanAfford(amount))
            {
                debtor.Pay(amount);
                creditor?.Receive(amount);
                LogMoney(debtor, creditor, amount);
                return true;
            }

            // Try to raise cash automatically (UI should offer these choices
            // first; this is the last-resort liquidation).
            if (debtor.RaiseableCash() >= amount)
            {
                LiquidateToPay(debtor, amount);
                debtor.Pay(amount);
                creditor?.Receive(amount);
                LogMoney(debtor, creditor, amount);
                return true;
            }

            DeclareBankruptcy(debtor, creditor);
            return false;
        }

        private void LiquidateToPay(Player debtor, int amount)
        {
            // Sell buildings first (half price), then mortgage properties.
            foreach (var group in System.Enum.GetValues(typeof(PropertyGroup)))
            {
                if (debtor.Cash >= amount) break;
                bank.LiquidateGroupBuildings(debtor, (PropertyGroup)group);
            }
            foreach (var p in new List<Property>(debtor.Properties))
            {
                if (debtor.Cash >= amount) break;
                if (!p.IsMortgaged && p.Houses == 0 && !p.HasHotel)
                    bank.Mortgage(debtor, p);
            }
        }

        private void DeclareBankruptcy(Player debtor, Player creditor)
        {
            debtor.IsBankrupt = true;
            Events.Enqueue(new GameEvent { Kind = GameEventKind.Bankrupt, Player = debtor, Other = creditor });

            // Houses/hotels return to the Bank for half their cost.
            foreach (var group in System.Enum.GetValues(typeof(PropertyGroup)))
                bank.LiquidateGroupBuildings(debtor, (PropertyGroup)group);

            if (creditor != null)
            {
                // Everything of value goes to the creditor.
                creditor.Receive(Mathf.Max(0, debtor.Cash));
                debtor.Cash = 0;
                foreach (var p in new List<Property>(debtor.Properties))
                {
                    debtor.Properties.Remove(p);
                    p.Owner = creditor;
                    creditor.Properties.Add(p);
                    if (p.IsMortgaged)
                    {
                        // New owner must at once pay the Bank 10% interest.
                        creditor.Pay(p.MortgageValue / 10);
                    }
                }
            }
            else
            {
                // Owed to the Bank, which holds no auctions: its cities go back on
                // the board without an owner.
                debtor.Cash = 0;
                foreach (var p in new List<Property>(debtor.Properties))
                {
                    debtor.Properties.Remove(p);
                    p.Owner = null;
                    p.IsMortgaged = false;
                }
            }

            // Removing a player shifts every later index in the list down by
            // one. Without correcting the turn cursor, the player sitting after
            // the bankrupt one silently loses a turn and the one before plays
            // twice. Covers both "a player before the cursor left" and "the
            // player holding the turn went bankrupt" (then the cursor must step
            // back so the next EndTurn lands on their successor, not past them).
            int removedIndex = Players.IndexOf(debtor);
            Players.Remove(debtor);
            if (removedIndex >= 0 && removedIndex <= currentPlayerIndex)
                currentPlayerIndex--;

            CheckForWinner();
        }

        /// <summary>A street may be mortgaged only when its whole group has no buildings.</summary>
        public bool GroupHasNoBuildings(PropertyGroup group) =>
            board.PropertiesInGroup(group).All(p => p.Houses == 0 && !p.HasHotel);

        /// <summary>Open a trade offer from the current player (UI entry point).</summary>
        public bool ProposeTrade(TradeOffer fromCurrent, TradeOffer fromOther)
        {
            return trade.Propose(fromCurrent, fromOther);
        }

        // ---- Turn end / win ------------------------------------------------

        public void EndTurn()
        {
            if (!MatchRunning) return;
            dice.EndTurn();
            turnRolled = false;

            if (Players.Count == 0) return;
            do
            {
                turnsThisRound++;
                if (turnsThisRound >= Players.Count)
                {
                    turnsThisRound = 0;
                    if (TimeExpired) { FinishRoundThenValue(); return; }
                }
                currentPlayerIndex = (currentPlayerIndex + 1) % Players.Count;
                CurrentPlayer = Players[currentPlayerIndex];
            }
            while (MissesTurn(CurrentPlayer));
            BeginTurn();
        }

        /// <summary>A player in jail misses one turn and is free after it.</summary>
        private bool MissesTurn(Player player)
        {
            if (!player.InJail) return false;
            player.InJail = false;
            Events.Enqueue(new GameEvent { Kind = GameEventKind.MissedTurn, Player = player });
            return true;
        }

        private void CheckForWinner()
        {
            if (Players.Count == 1)
            {
                Winner = Players[0];
                EndMatch();
            }
        }

        /// <summary>
        /// Clock ended: finish the current round so every player has had the
        /// same number of turns, then the richest by net worth wins.
        /// </summary>
        private void EndMatchByTime()
        {
            // Finish the round: keep playing until the turn returns to the
            // player who started this round, then value everyone.
            // (Simplified here: value immediately — the UI layer completes
            // the round by calling FinishRoundThenValue().)
            FinishRoundThenValue();
        }

        public void FinishRoundThenValue()
        {
            Winner = Players.OrderByDescending(p => p.NetWorth()).FirstOrDefault();
            EndMatch();
        }

        private void EndMatch()
        {
            MatchRunning = false;
            MatchOver = true;
        }
    }
}
