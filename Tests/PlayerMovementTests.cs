using BankAlHazz;
using Xunit;

namespace BankAlHazz.Tests
{
    /// <summary>
    /// Movement and net-worth rules (GAME_DESIGN.md §4.1 and §4.8).
    /// </summary>
    public class PlayerMovementTests
    {
        [Fact]
        public void MovingForward_WrapsAroundTheBoard()
        {
            var player = new Player { Position = 38 };
            bool passedGo = player.Move(4, 40);

            Assert.Equal(2, player.Position);
            Assert.True(passedGo);
        }

        [Fact]
        public void LandingExactlyOnGo_CountsAsPassingIt()
        {
            // §4.1: "Passing or landing on GO pays 200 EGP".
            var player = new Player { Position = 36 };
            bool passedGo = player.Move(4, 40);

            Assert.Equal(0, player.Position);
            Assert.True(passedGo);
        }

        [Fact]
        public void MovingWithoutPassingGo_DoesNotPay()
        {
            var player = new Player { Position = 10 };
            Assert.False(player.Move(5, 40));
            Assert.Equal(15, player.Position);
        }

        [Fact]
        public void MovingBackwards_StaysOnTheBoard()
        {
            // The Chance deck has a "Go Back 3 Spaces" card (§4.5). From square 1
            // that lands on 38, never on a negative square: C# gives -2 for
            // (1-3) % 40, which would index outside the board.
            var player = new Player { Position = 1 };
            player.Move(-3, 40);

            Assert.Equal(38, player.Position);
        }

        [Fact]
        public void MovingBackwards_IsNotPaidAsPassingGo()
        {
            var player = new Player { Position = 1 };
            bool passedGo = player.Move(-3, 40);

            Assert.False(passedGo);
        }

        // ---- Net worth (§4.8 valuation) -------------------------------------

        [Fact]
        public void NetWorth_CountsCashAndPrintedPrices()
        {
            var board = new Board();
            board.Build(40);
            var giza = board.GetSquare(39).Property; // 400

            var player = new Player { Cash = 1000 };
            giza.Owner = player;
            player.Properties.Add(giza);

            Assert.Equal(1400, player.NetWorth());
        }

        [Fact]
        public void NetWorth_CountsMortgagedPropertyAtHalfPrice()
        {
            var board = new Board();
            board.Build(40);
            var giza = board.GetSquare(39).Property; // 400 -> 200 mortgaged
            giza.IsMortgaged = true;

            var player = new Player { Cash = 1000 };
            giza.Owner = player;
            player.Properties.Add(giza);

            Assert.Equal(1200, player.NetWorth());
        }

        [Fact]
        public void NetWorth_CountsHousesAtPurchasePrice()
        {
            var board = new Board();
            board.Build(40);
            var giza = board.GetSquare(39).Property; // 400, house cost 200
            giza.Houses = 3;

            var player = new Player { Cash = 0 };
            giza.Owner = player;
            player.Properties.Add(giza);

            Assert.Equal(400 + 3 * 200, player.NetWorth());
        }
    }
}
