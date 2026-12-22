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
            game.Initialize(board, new Bank(), dice, new ChanceDeck(), new CommunityChestDeck(), auction, new Trade());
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
        public void LeavingJailByDoublesStillAllowsBuyingButNotRollingAgain()
        {
            var p = game.CurrentPlayer;
            game.SendToJail(p);
            Rig((a, b) => a == 4 && b == 4); // jail 10 -> 18 Ismailia
            game.RollDice();
            Assert.False(p.InJail);
            Assert.Equal(18, p.Position);
            Assert.Same(p, game.CurrentPlayer);
            Assert.False(game.CanRoll);
            Assert.True(game.TryBuyCurrentProperty());
        }

        [Fact]
        public void AFailedJailRollKeepsThePlayerInside()
        {
            var p = game.CurrentPlayer;
            game.SendToJail(p);
            Rig((a, b) => a != b);
            game.RollDice();
            Assert.True(p.InJail);
            Assert.False(game.CanRoll);
            Assert.Contains(game.Events, e => e.Kind == GameEventKind.StayInJail);
        }

        [Theory]
        [InlineData(28)]
        [InlineData(32)]
        [InlineData(40)]
        public void CardsThatNameAPlaceFindItOnEveryBoardSize(int size)
        {
            board.Build(size);
            Assert.Equal("Giza — Pyramids", board.GetSquare(board.IndexOfClassicSquare(39)).NameEn);
            Assert.InRange(board.IndexOfClassicSquare(37), 1, size - 1);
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
