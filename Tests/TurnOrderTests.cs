using System.Collections.Generic;
using System.Linq;
using BankAlHazz;
using Xunit;

namespace BankAlHazz.Tests
{
    /// <summary>
    /// Turn loop and bankruptcy rules (GAME_DESIGN.md §4.8).
    /// A bankrupt player is removed from the match at once; the turn order of
    /// everybody still playing must survive that removal untouched.
    /// </summary>
    public class TurnOrderTests
    {
        private readonly GameManager game = new GameManager();
        private readonly Board board = new Board();

        public TurnOrderTests()
        {
            game.Initialize(board, new Bank(), new Dice(), new ChanceDeck(),
                new CommunityChestDeck(), new Auction(), new Trade());
        }

        private static List<Player> Seats(int count)
        {
            var players = new List<Player>();
            for (int i = 0; i < count; i++)
                players.Add(new Player { DisplayName = $"P{i}", SeatIndex = i });
            return players;
        }

        [Fact]
        public void StartMatch_SeatsEveryPlayerOnGoWithTheStartingCash()
        {
            var players = Seats(4);
            game.StartMatch(players, 60, 40);

            Assert.All(game.Players, p => Assert.Equal(0, p.Position));
            Assert.All(game.Players, p => Assert.Equal(GameConfig.StartingCash, p.Cash));
            Assert.Equal(4, game.Players.Count);
            Assert.True(game.MatchRunning);
        }

        [Fact]
        public void StartMatch_ExcludesAHumanBankerSeatFromPlay()
        {
            var players = Seats(3);
            players.Add(new Player { DisplayName = "Banker", IsBankerSeat = true });

            game.StartMatch(players, 60, 40);

            Assert.Equal(3, game.Players.Count);
            Assert.DoesNotContain(game.Players, p => p.IsBankerSeat);
        }

        [Fact]
        public void EndTurn_VisitsEveryPlayerOnceBeforeComingBackAround()
        {
            var players = Seats(4);
            game.StartMatch(players, 60, 40);

            var seen = new List<Player>();
            for (int i = 0; i < 4; i++)
            {
                seen.Add(game.CurrentPlayer);
                game.EndTurn();
            }

            Assert.Equal(4, seen.Distinct().Count());
            Assert.Equal(seen[0], game.CurrentPlayer); // wrapped back to the start
        }

        [Fact]
        public void Bankruptcy_DoesNotSkipTheTurnOfAPlayerStillInTheMatch()
        {
            // Removing a player from the list shifts every later index down by
            // one. If the turn cursor is not corrected, the player who was
            // sitting after the bankrupt one silently loses their turn.
            var players = Seats(4);
            game.StartMatch(players, 60, 40);

            // Walk the cursor to the second seat, then bankrupt the FIRST seat,
            // which sits before the cursor in the list.
            var order = new List<Player>();
            for (int i = 0; i < 4; i++) { order.Add(game.CurrentPlayer); game.EndTurn(); }

            var victim = order[0];
            var currentBefore = order[1];
            game.EndTurn();                 // cursor now on order[1]
            Assert.Equal(currentBefore, game.CurrentPlayer);

            // Bankrupt a player who is NOT the one holding the turn.
            victim.Cash = 0;
            game.Charge(victim, 5000, null);
            Assert.True(victim.IsBankrupt);
            Assert.Equal(3, game.Players.Count);

            // The player whose turn it was must still be the one holding it.
            Assert.Equal(currentBefore, game.CurrentPlayer);

            // And the next three turns must cover the three survivors exactly.
            var afterward = new List<Player>();
            for (int i = 0; i < 3; i++) { afterward.Add(game.CurrentPlayer); game.EndTurn(); }

            Assert.Equal(3, afterward.Distinct().Count());
            Assert.DoesNotContain(victim, afterward);
        }

        [Fact]
        public void Charge_NeverLeavesAPlayerWithNegativeCash()
        {
            // Either the debt is paid in full or the player is bankrupt. A
            // negative balance is neither, and it silently breaks net-worth
            // scoring at the end of a timed match.
            var players = Seats(2);
            game.StartMatch(players, 60, 40);
            var debtor = game.Players[0];
            debtor.Cash = 10;

            game.Charge(debtor, 900, game.Players[1]);

            Assert.True(debtor.Cash >= 0, $"debtor left holding {debtor.Cash} EGP");
        }

        [Fact]
        public void LastPlayerStanding_WinsTheMatch()
        {
            var players = Seats(2);
            game.StartMatch(players, 60, 40);
            var loser = game.Players[0];
            var winner = game.Players[1];

            loser.Cash = 0;
            game.Charge(loser, 5000, winner);

            Assert.True(game.MatchOver);
            Assert.Equal(winner, game.Winner);
        }

        [Fact]
        public void TimedMatch_IsWonByTheRichestNetWorth()
        {
            var players = Seats(3);
            game.StartMatch(players, 30, 40);
            game.Players[0].Cash = 500;
            game.Players[1].Cash = 2500;
            game.Players[2].Cash = 1200;

            game.FinishRoundThenValue();

            Assert.True(game.MatchOver);
            Assert.Equal(game.Players[1], game.Winner);
        }

        [Fact]
        public void MatchLength_SelectsTheRuleset()
        {
            Assert.Equal(MatchRuleset.Quick15, GameManager.RulesetForLength(15));
            Assert.Equal(MatchRuleset.Short30, GameManager.RulesetForLength(30));
            Assert.Equal(MatchRuleset.Standard45, GameManager.RulesetForLength(45));
            Assert.Equal(MatchRuleset.Classic60, GameManager.RulesetForLength(60));
        }

        [Fact]
        public void QuickMatches_AllowHotelsAfterThreeHouses()
        {
            // §4.9: hotel after 3 houses in the 15- and 30-minute rulesets.
            game.StartMatch(Seats(2), 15, 40);
            Assert.Equal(GameConfig.HousesForHotelQuick, game.HousesForHotel);

            var longGame = new GameManager();
            longGame.Initialize(new Board(), new Bank(), new Dice(), new ChanceDeck(),
                new CommunityChestDeck(), new Auction(), new Trade());
            longGame.StartMatch(Seats(2), 60, 40);
            Assert.Equal(GameConfig.HousesForHotelClassic, longGame.HousesForHotel);
        }

        [Fact]
        public void SmallerBoards_ScaleTheStartingCashDown()
        {
            // §4.2: starting cash is ~26% of that board's total property value.
            game.StartMatch(Seats(2), 60, 28);

            Assert.True(game.Players[0].Cash < GameConfig.StartingCash,
                "a 28-square board should start players with less than the 40-board's 1500");
            Assert.True(game.Players[0].Cash >= 500);
        }
    }
}
