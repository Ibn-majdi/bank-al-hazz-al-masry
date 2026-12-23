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
        [SerializeField] private ChanceDeck chanceDeck;
        [SerializeField] private CommunityChestDeck chestDeck;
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
        private int lastSteps;   // how far the last move was: rents of utilities follow it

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
                foreach (var p in Players) h = ((h * 31 + p.SeatIndex) * 31 + p.Cash) * 31 + p.Position + (p.InJail ? 97 : 0) + p.GetOutOfJailFreeCards * 193 + CardsOf(p) * 389;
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

        public float TurnTimerSeconds =>
            ruleset == MatchRuleset.Quick15 ? GameConfig.TurnTimerQuickSeconds
                                            : GameConfig.TurnTimerClassicSeconds;

        public int HousesForHotel =>
            (ruleset == MatchRuleset.Quick15 || ruleset == MatchRuleset.Short30)
                ? GameConfig.HousesForHotelQuick
                : GameConfig.HousesForHotelClassic;

        public bool QuickJail => ruleset == MatchRuleset.Quick15 || ruleset == MatchRuleset.Short30;

        // ---- Setup -------------------------------------------------------

        /// <summary>
        /// Wire the match up explicitly, without a Unity scene. Used by tests
        /// and, later, by the authoritative host, which owns the true state and
        /// has no Inspector to drag references into.
        /// </summary>
        public void Initialize(Board boardToUse, Bank bankToUse, Dice diceToUse,
            ChanceDeck chance, CommunityChestDeck chest, Auction auctionToUse, Trade tradeToUse)
        {
            board = boardToUse;
            bank = bankToUse;
            dice = diceToUse;
            chanceDeck = chance;
            chestDeck = chest;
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
            chanceDeck.Reset(seed);
            chestDeck.Reset(seed + 1);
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
                p.Cash = StartingCashForBoard();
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

        /// <summary>
        /// Starting cash scales to ~26% of the board's total property value
        /// (classic: 1500 / 5830). The 40-board keeps the classic 1500.
        /// </summary>
        public int StartingCashForBoard()
        {
            if (BoardSize == GameConfig.ClassicBoardSize) return GameConfig.StartingCash;
            int total = board.TotalPropertyValue();
            return Mathf.Max(500, Mathf.RoundToInt(total * 0.26f / 50f) * 50);
        }

        // ---- Turn loop ---------------------------------------------------

        private void BeginTurn()
        {
            turnRolled = false;
            cardPlayed = false;
            TurnTimeRemaining = TurnTimerSeconds;
        }

        /// <summary>Give the current player a full turn clock (the UI calls this when it hands over control).</summary>
        public void RestartTurnClock() => TurnTimeRemaining = TurnTimerSeconds;

        private void Update()
        {
            if (!MatchRunning || MatchOver) return;

            MatchTimeRemaining -= Time.deltaTime;
            TurnTimeRemaining -= Time.deltaTime;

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

            if (CurrentPlayer.InJail)
            {
                ResolveJailRoll();
                return;
            }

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
            TurnTimeRemaining = TurnTimerSeconds;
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
                case PowerCards.JailKey: return p.InJail && !turnRolled;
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
                case PowerCards.JailKey: p.InJail = false; p.JailTurns = 0; break;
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
            lastSteps = steps;
            int from = CurrentPlayer.Position;
            bool passedGo = CurrentPlayer.Move(steps, board.Size);
            LogMove(CurrentPlayer, from, false);
            if (passedGo) PaySalary(CurrentPlayer);
            ResolveLanding(CurrentPlayer, board.GetSquare(CurrentPlayer.Position), lastSteps);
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
                case SquareType.Chance:
                    ResolveChance(player);
                    break;
                case SquareType.CommunityChest:
                    ResolveCommunityChest(player);
                    break;
                case SquareType.IncomeTax:
                    Charge(player, GameConfig.IncomeTax, null);
                    break;
                case SquareType.LuxuryTax:
                    Charge(player, GameConfig.LuxuryTax, null);
                    break;
                case SquareType.GoToJail:
                    SendToJail(player);
                    break;
                default:
                    break; // GO, Jail/Just Visiting, Free Parking: nothing happens
            }
        }

        private void ResolvePropertyLanding(Player player, Property property, int diceTotal)
        {
            if (!property.IsOwned)
            {
                // UI offers Buy; declining starts a mandatory auction.
                // GameManager exposes the choice via TryBuy / DeclineToBuy.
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

        /// <summary>Decline to buy: the Bank immediately auctions the property.</summary>
        public void DeclineToBuy()
        {
            var sq = board.GetSquare(CurrentPlayer.Position);
            if (sq.Property == null || sq.Property.IsOwned) return;
            auction.StartAuction(sq.Property, Players);
        }

        // ---- Jail ----------------------------------------------------------

        public void SendToJail(Player player)
        {
            player.Position = board.JailIndex;
            player.InJail = true;
            player.JailTurns = 0;
            dice.EndTurn();
            Events.Enqueue(new GameEvent { Kind = GameEventKind.Jailed, Player = player, To = player.Position });
        }

        private void ResolveJailRoll()
        {
            var player = CurrentPlayer;
            player.JailTurns++;

            int maxTurns = QuickJail ? 1 : 3;
            bool doubles = dice.IsDoubles;
            if (!doubles && player.JailTurns < maxTurns)
            {
                // Still in jail; may pay or use a card before the next roll.
                Events.Enqueue(new GameEvent { Kind = GameEventKind.StayInJail, Player = player });
                return;
            }

            // Out: by doubles for free, or by the forced fine on the last try.
            // Either way turnRolled stays true, so doubles give no extra roll,
            // but the player can still buy the property they land on.
            if (!doubles && !Charge(player, GameConfig.JailFine, null)) return;
            player.InJail = false;
            player.JailTurns = 0;
            Events.Enqueue(new GameEvent { Kind = GameEventKind.LeftJail, Player = player });
            MoveCurrentPlayer(dice.Total);
        }

        /// <summary>Pay the 50 EGP fine before rolling to leave jail.</summary>
        public bool PayJailFine()
        {
            if (!CurrentPlayer.InJail || !CurrentPlayer.CanAfford(GameConfig.JailFine)) return false;
            CurrentPlayer.Pay(GameConfig.JailFine);
            LogMoney(CurrentPlayer, null, GameConfig.JailFine);
            CurrentPlayer.InJail = false;
            CurrentPlayer.JailTurns = 0;
            return true;
        }

        /// <summary>Use a Get Out of Jail Free card to leave jail.</summary>
        public bool UseJailFreeCard()
        {
            if (!CurrentPlayer.InJail || CurrentPlayer.GetOutOfJailFreeCards <= 0) return false;
            CurrentPlayer.GetOutOfJailFreeCards--;
            CurrentPlayer.InJail = false;
            CurrentPlayer.JailTurns = 0;
            chanceDeck.ReturnJailFreeCard();
            return true;
        }

        // ---- Cards ---------------------------------------------------------

        private void ResolveChance(Player player)
        {
            var card = chanceDeck.Draw();
            Events.Enqueue(new GameEvent { Kind = GameEventKind.Card, Player = player, IsChance = true, TextAr = card.TextAr, TextEn = card.TextEn });
            ApplyChanceCard(player, card);
        }

        private void ResolveCommunityChest(Player player)
        {
            var card = chestDeck.Draw();
            Events.Enqueue(new GameEvent { Kind = GameEventKind.Card, Player = player, IsChance = false, TextAr = card.TextAr, TextEn = card.TextEn });
            ApplyCommunityChestCard(player, card);
        }

        private void ApplyChanceCard(Player player, ChanceCard card)
        {
            switch (card.Effect)
            {
                case ChanceEffect.AdvanceToGo:
                    int cardFrom = player.Position;
                    player.Position = board.GoIndex;
                    LogMove(player, cardFrom, false);
                    PaySalary(player);
                    break;
                case ChanceEffect.AdvanceToSquare:
                    AdvancePlayerTo(player, board.IndexOfClassicSquare(card.Amount));
                    break;
                case ChanceEffect.AdvanceToNearestTransport:
                    AdvanceToNearest(player, SquareType.Transport);
                    break;
                case ChanceEffect.AdvanceToNearestUtility:
                    AdvanceToNearest(player, SquareType.Utility);
                    break;
                case ChanceEffect.GoBackThree:
                    int backFrom = player.Position;
                    player.Move(-3, board.Size);
                    LogMove(player, backFrom, true);
                    ResolveLanding(player, board.GetSquare(player.Position), lastSteps);
                    break;
                case ChanceEffect.GoToJail:
                    SendToJail(player);
                    break;
                case ChanceEffect.CollectMoney:
                    Collect(player, card.Amount);
                    break;
                case ChanceEffect.PayMoney:
                    Charge(player, card.Amount, null);
                    break;
                case ChanceEffect.PayEachPlayer:
                    // Through Charge, so nobody is left with negative cash.
                    foreach (var other in new List<Player>(Players))
                        if (other != player && !Charge(player, card.Amount, other)) break;
                    break;
                case ChanceEffect.PayRepairs:
                    Charge(player, RepairCost(player, card.RepairPerHouse, card.RepairPerHotel), null);
                    break;
                case ChanceEffect.GetOutOfJailFree:
                    player.GetOutOfJailFreeCards++;
                    break;
            }
        }

        private void ApplyCommunityChestCard(Player player, CommunityChestCard card)
        {
            switch (card.Effect)
            {
                case CommunityChestEffect.AdvanceToGo:
                    int cardFrom = player.Position;
                    player.Position = board.GoIndex;
                    LogMove(player, cardFrom, false);
                    PaySalary(player);
                    break;
                case CommunityChestEffect.GoToJail:
                    SendToJail(player);
                    break;
                case CommunityChestEffect.CollectMoney:
                    Collect(player, card.Amount);
                    break;
                case CommunityChestEffect.PayMoney:
                    Charge(player, card.Amount, null);
                    break;
                case CommunityChestEffect.CollectFromEachPlayer:
                    foreach (var other in new List<Player>(Players))
                        if (other != player) Charge(other, card.Amount, player);
                    break;
                case CommunityChestEffect.PayRepairs:
                    Charge(player, RepairCost(player, card.RepairPerHouse, card.RepairPerHotel), null);
                    break;
                case CommunityChestEffect.GetOutOfJailFree:
                    player.GetOutOfJailFreeCards++;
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

        private void AdvancePlayerTo(Player player, int index)
        {
            int from = player.Position;
            bool passedGo = index < from;
            player.Position = index;
            LogMove(player, from, false);
            if (passedGo) PaySalary(player);
            ResolveLanding(player, board.GetSquare(index), lastSteps);
        }

        private void AdvanceToNearest(Player player, SquareType type)
        {
            for (int i = 1; i <= board.Size; i++)
            {
                int idx = (player.Position + i) % board.Size;
                if (board.GetSquare(idx).Type == type)
                {
                    AdvancePlayerTo(player, idx);
                    return;
                }
            }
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
                creditor.GetOutOfJailFreeCards += debtor.GetOutOfJailFreeCards;
            }
            else
            {
                // Owed to the Bank. The rules say the Bank auctions these one by
                // one; Auction holds a single lot, so starting several would lose
                // all but the last. They go back on the board unowned instead.
                debtor.Cash = 0;
                foreach (var p in new List<Property>(debtor.Properties))
                {
                    debtor.Properties.Remove(p);
                    p.Owner = null;
                    p.IsMortgaged = false;
                }
            }
            debtor.GetOutOfJailFreeCards = 0;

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
            turnsThisRound++;
            if (turnsThisRound >= Players.Count)
            {
                turnsThisRound = 0;
                if (TimeExpired) { FinishRoundThenValue(); return; }
            }
            currentPlayerIndex = (currentPlayerIndex + 1) % Players.Count;
            CurrentPlayer = Players[currentPlayerIndex];
            BeginTurn();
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
