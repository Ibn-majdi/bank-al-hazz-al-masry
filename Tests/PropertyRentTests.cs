using BankAlHazz;
using Xunit;

namespace BankAlHazz.Tests
{
    /// <summary>
    /// Rent rules from GAME_DESIGN.md §4.2, checked against the Hasbro deed
    /// values the design document commits to.
    /// </summary>
    public class PropertyRentTests
    {
        private readonly Board board = new Board();

        public PropertyRentTests() => board.Build(40);

        private Property Street(int index) => board.GetSquare(index).Property;

        // ---- Streets ---------------------------------------------------------

        [Fact]
        public void BareStreet_ChargesItsBaseRent()
        {
            var giza = Street(39); // 400 / base 50
            var owner = new Player();
            giza.Owner = owner;

            Assert.Equal(50, giza.CurrentRent(0, 0, 7, ownerHasFullSet: false));
        }

        [Fact]
        public void FullColourSetWithNoBuildings_DoublesTheBaseRent()
        {
            var giza = Street(39);
            giza.Owner = new Player();

            Assert.Equal(100, giza.CurrentRent(0, 0, 7, ownerHasFullSet: true));
        }

        [Fact]
        public void MortgagedProperty_ChargesNothing()
        {
            var giza = Street(39);
            giza.Owner = new Player();
            giza.IsMortgaged = true;

            Assert.Equal(0, giza.CurrentRent(0, 0, 7, ownerHasFullSet: true));
        }

        [Fact]
        public void UnownedProperty_ChargesNothing()
        {
            Assert.Equal(0, Street(39).CurrentRent(0, 0, 7, ownerHasFullSet: false));
        }

        [Theory]
        // The classic deed ladder for the most expensive street: site / 1 / 2 / 3 / 4 houses.
        [InlineData(1, 200)]
        [InlineData(2, 600)]
        [InlineData(3, 1400)]
        [InlineData(4, 1700)]
        public void MostExpensiveStreet_FollowsTheClassicHouseLadder(int houses, int expectedRent)
        {
            var giza = Street(39); // 400 EGP — the classic 400 deed
            giza.Owner = new Player();
            giza.Houses = houses;

            Assert.Equal(expectedRent, giza.CurrentRent(0, 0, 7, ownerHasFullSet: true));
        }

        [Fact]
        public void MostExpensiveStreet_ChargesHotelRent()
        {
            var giza = Street(39);
            giza.Owner = new Player();
            giza.HasHotel = true;

            Assert.Equal(2000, giza.CurrentRent(0, 0, 7, ownerHasFullSet: true));
        }

        [Fact]
        public void CheapestStreet_FollowsTheClassicLadder()
        {
            var fayoum = Street(1); // 60 / base 2
            fayoum.Owner = new Player();

            Assert.Equal(2, fayoum.CurrentRent(0, 0, 7, false));
            fayoum.Houses = 1;
            Assert.Equal(10, fayoum.CurrentRent(0, 0, 7, true));
            fayoum.Houses = 4;
            Assert.Equal(160, fayoum.CurrentRent(0, 0, 7, true));
            fayoum.Houses = 0;
            fayoum.HasHotel = true;
            Assert.Equal(250, fayoum.CurrentRent(0, 0, 7, true));
        }

        // ---- Transports --------------------------------------------------------

        [Theory]
        [InlineData(1, 25)]
        [InlineData(2, 50)]
        [InlineData(3, 100)]
        [InlineData(4, 200)]
        public void TransportRent_DoublesWithEachOneOwned(int owned, int expectedRent)
        {
            var ramses = Street(5);
            ramses.Owner = new Player();

            Assert.Equal(expectedRent, ramses.CurrentRent(owned, 0, 7, false));
        }

        // ---- Utilities -----------------------------------------------------------

        [Fact]
        public void OneUtility_ChargesFourTimesTheDice()
        {
            var electricity = Street(12);
            electricity.Owner = new Player();

            Assert.Equal(4 * 9, electricity.CurrentRent(0, 1, 9, false));
        }

        [Fact]
        public void BothUtilities_ChargeTenTimesTheDice()
        {
            var electricity = Street(12);
            electricity.Owner = new Player();

            Assert.Equal(10 * 9, electricity.CurrentRent(0, 2, 9, false));
        }

        // ---- Prices ----------------------------------------------------------------

        [Fact]
        public void EveryTransport_Costs200AndEveryUtility150()
        {
            foreach (var square in board.Squares)
            {
                if (square.Property == null) continue;
                if (square.Property.IsTransport) Assert.Equal(200, square.Property.Price);
                if (square.Property.IsUtility) Assert.Equal(150, square.Property.Price);
            }
        }

        [Fact]
        public void MortgageValue_IsAlwaysHalfThePrintedPrice()
        {
            foreach (var square in board.Squares)
            {
                if (square.Property == null) continue;
                Assert.Equal(square.Property.Price / 2, square.Property.MortgageValue);
            }
        }

        [Fact]
        public void HouseCost_FollowsTheColourGroupTiers()
        {
            Assert.Equal(50, Street(1).HouseCost);    // Brown
            Assert.Equal(50, Street(6).HouseCost);    // Light blue
            Assert.Equal(100, Street(11).HouseCost);  // Pink
            Assert.Equal(100, Street(16).HouseCost);  // Orange
            Assert.Equal(150, Street(21).HouseCost);  // Red
            Assert.Equal(150, Street(26).HouseCost);  // Yellow
            Assert.Equal(200, Street(31).HouseCost);  // Green
            Assert.Equal(200, Street(39).HouseCost);  // Dark blue
        }
    }
}
