using System.Collections.Generic;
using System.Linq;
using BankAlHazz;
using Xunit;

namespace BankAlHazz.Tests
{
    public class RollFlowTests
    {
        private readonly Board board = new Board();
        private readonly Dice dice = new Dice();
        private readonly Auction auction = new Auction();
        private readonly GameManager game = new GameManager();

        public RollFlowTests()
        {
            game.Initialize(board, new Bank(), dice, new LuckDeck(), new CourtDeck(), auction, new Trade());
            game.StartMatch(new List<Player> { new Player(), new Player() }, 60, 40);
        }

        /// <summary>Make the next roll come out the way the test needs.</summary>
        private void Rig(System.Func<int, int, bool> wanted)
        {
            for (int seed = 0; ; seed++)
            {
                var r = new System.Random(seed);
                if (!wanted(r.Next(1, 7), r.Next(1, 7))) continue;
                // RollWithSeed also rolls once, so hand Dice a fresh generator directly.
                typeof(Dice).GetField("rng", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                    .SetValue(dice, new System.Random(seed));
                return;
            }
        }

        [Fact]
        public void DoublesLetTheSamePlayerRollAgain()
        {
            Rig((a, b) => a == 3 && b == 3); // square 6, a street
            var p = game.CurrentPlayer;
            game.RollDice();
            Assert.Same(p, game.CurrentPlayer);
            Assert.True(game.CanRoll);
        }

        [Fact]
        public void AnOrdinaryRollIsTheOnlyOneThisTurn()
        {
            Rig((a, b) => a + b == 3);
            game.RollDice();
            Assert.False(game.CanRoll);
        }

        [Fact]
        public void LandingOnTheJailClosesTheNextTurn()
        {
            Player jailed = game.CurrentPlayer, free = game.Players.First(q => q != jailed);
            Rig((a, b) => a == 5 && b == 5); // the jail, by doubles
            game.RollDice();
            Assert.True(jailed.InJail);
            Assert.False(game.CanRoll);

            game.EndTurn();
            Assert.Same(free, game.CurrentPlayer);
            game.EndTurn();
            Assert.Same(free, game.CurrentPlayer); // twice in a row
            Assert.False(jailed.InJail);
            Assert.Contains(game.Events, e => e.Kind == GameEventKind.MissedTurn && e.Player == jailed);
            game.EndTurn();
            Assert.Same(jailed, game.CurrentPlayer);
            Assert.True(game.CanRoll);
        }

        [Fact]
        public void TwoPlayersInJailBothMissOneTurn()
        {
            Player first = game.CurrentPlayer;
            game.SendToJail(first);
            game.EndTurn();
            game.SendToJail(game.CurrentPlayer);
            game.EndTurn();
            Assert.Same(first, game.CurrentPlayer);
            Assert.DoesNotContain(game.Players, q => q.InJail);
        }

        [Fact]
        public void AMissedTurnStillCountsInTheLastRound()
        {
            game.SendToJail(game.CurrentPlayer);
            game.EndTurn();
            game.EndTurn(); // the jailed player's turn is skipped here, on its way round
            game.SyncClock(0, true);
            game.EndTurn();
            Assert.True(game.MatchOver);
        }

        [Theory]
        [InlineData(20, GameConfig.LoungeBonus)]
        [InlineData(26, GameConfig.GiftSquare)]
        public void TheLoungeAndTheGiftsPay(int from, int gain)
        {
            var p = game.CurrentPlayer;
            p.Position = from;
            Rig((a, b) => a == 4 && b == 6);
            game.RollDice();
            Assert.Equal(GameConfig.StartingCash + gain, p.Cash);
        }

        [Fact]
        public void LuckNeverCostsAndTheCourtNeverPays()
        {
            Assert.All(new LuckDeck().Cards, c => Assert.True(c.Effect <= CardEffect.AdvanceToGo));
            Assert.All(new CourtDeck().Cards, c => Assert.True(c.Effect >= CardEffect.Pay));
            Assert.All(new LuckDeck().Cards.Concat(new CourtDeck().Cards), c => Assert.True(c.Amount > 0 || c.Effect == CardEffect.AdvanceToGo || c.Effect == CardEffect.GoToJail));
        }

        [Fact]
        public void AuctionClosesWithNoSaleWhenEverybodyPasses()
        {
            var lot = board.GetSquare(1).Property;
            auction.StartAuction(lot, game.Players);
            foreach (var p in game.Players.ToList()) auction.Pass(p);
            Assert.False(auction.IsRunning);
            Assert.Null(lot.Owner);
        }

        [Fact]
        public void TheOnlyPlayerLeftInAnAuctionMayStillBid()
        {
            var lot = board.GetSquare(1).Property;
            auction.StartAuction(lot, game.Players);
            auction.Pass(game.Players[0]);
            Assert.True(auction.PlaceBid(game.Players[1], 10));
            Assert.True(auction.IsRunning || lot.Owner == game.Players[1]);
        }

        [Fact]
        public void MoneyEventsExplainEveryChangeInCash()
        {
            var start = game.Players.ToDictionary(p => p, p => p.Cash);
            for (int turn = 0; turn < 60 && game.MatchRunning; turn++)
            {
                while (game.CanRoll) game.RollDice();
                game.EndTurn();
            }
            foreach (var p in game.Players)
            {
                int net = game.Events.Where(e => e.Kind == GameEventKind.Money)
                    .Sum(e => (e.Other == p ? e.Amount : 0) - (e.Player == p ? e.Amount : 0));
                Assert.Equal(p.Cash, start[p] + net);
            }
        }
    }
}
