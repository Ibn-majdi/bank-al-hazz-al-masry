using System.Linq;
using BankAlHazz;
using Xunit;

namespace BankAlHazz.Tests
{
    /// <summary>
    /// Bank rules from GAME_DESIGN.md §4.3: finite building supply
    /// (32 houses, 12 hotels), even building, hotel only after 4 houses on
    /// every property in the set, buildings sell back at half price.
    /// </summary>
    public class BankTests
    {
        private Board board;
        private Bank bank;
        private Player owner;

        public BankTests()
        {
            board = new Board();
            board.Build(40);
            bank = new Bank();
            bank.Initialize(board);
            owner = new Player { DisplayName = "Tester", Cash = 100000 };
        }

        /// <summary>Give the player every street in a colour group.</summary>
        private void GiveFullSet(PropertyGroup group)
        {
            foreach (var p in board.PropertiesInGroup(group))
            {
                p.Owner = owner;
                owner.Properties.Add(p);
            }
        }

        /// <summary>
        /// Build up to <paramref name="target"/> houses on every street in the
        /// group, one pass at a time. Building all four on one street before
        /// touching the next is illegal (even building), so a test that wants a
        /// fully-built group has to go round the group house by house.
        /// </summary>
        private void BuildEvenly(PropertyGroup group, int target)
        {
            var streets = board.PropertiesInGroup(group);
            for (int level = 1; level <= target; level++)
                foreach (var p in streets)
                    Assert.True(bank.BuildHouse(owner, p),
                        $"could not build house {level} on {p.NameEn}");
        }

        // ---- Building supply ------------------------------------------------

        [Fact]
        public void BuildingSupply_StartsAtTheClassicAmounts()
        {
            Assert.Equal(32, bank.HousesRemaining);
            Assert.Equal(12, bank.HotelsRemaining);
        }

        [Fact]
        public void HouseSupply_NeverExceedsTheClassicThirtyTwo()
        {
            // Build a hotel, then liquidate the group. The 4 houses a hotel
            // swallows are returned to the Bank when the HOTEL is built; they
            // must not be returned a second time when the hotel is sold, or the
            // Bank invents houses out of nothing and the finite-supply rule
            // (the reason buildings get auctioned) stops meaning anything.
            GiveFullSet(PropertyGroup.Brown);
            var brown = board.PropertiesInGroup(PropertyGroup.Brown);
            BuildEvenly(PropertyGroup.Brown, 4);

            Assert.True(bank.BuildHotel(owner, brown[0], GameConfig.HousesForHotelClassic));
            bank.LiquidateGroupBuildings(owner, PropertyGroup.Brown);

            Assert.True(bank.HousesRemaining <= GameConfig.TotalHouses,
                $"Bank holds {bank.HousesRemaining} houses, more than the {GameConfig.TotalHouses} it owns.");
        }

        [Fact]
        public void SellingEveryBuilding_ReturnsTheBankToAFullSupply()
        {
            GiveFullSet(PropertyGroup.Brown);
            var brown = board.PropertiesInGroup(PropertyGroup.Brown);
            BuildEvenly(PropertyGroup.Brown, 4);
            bank.BuildHotel(owner, brown[0], GameConfig.HousesForHotelClassic);

            bank.LiquidateGroupBuildings(owner, PropertyGroup.Brown);

            Assert.Equal(GameConfig.TotalHouses, bank.HousesRemaining);
            Assert.Equal(GameConfig.TotalHotels, bank.HotelsRemaining);
        }

        [Theory]
        [InlineData(4, 125)] // four houses and the hotel at 50 each: 250 paid
        [InlineData(3, 100)] // quick match: three houses and the hotel
        public void AHotelSells_ForHalfOfEverythingPaidForIt(int houses, int back)
        {
            GiveFullSet(PropertyGroup.Brown);
            var brown = board.PropertiesInGroup(PropertyGroup.Brown);
            int before = owner.NetWorth();
            BuildEvenly(PropertyGroup.Brown, houses);
            bank.BuildHotel(owner, brown[0], houses);
            Assert.Equal(before, owner.NetWorth()); // building alone makes nobody richer or poorer

            int cash = owner.Cash, raise = owner.RaiseableCash();
            Assert.True(bank.SellHouse(owner, brown[0]));

            Assert.Equal(cash + back, owner.Cash);
            Assert.Equal(raise, owner.RaiseableCash());
            Assert.False(brown[0].HasHotel);
            Assert.Equal(GameConfig.TotalHotels, bank.HotelsRemaining);
            Assert.False(bank.SellHouse(owner, brown[0]));
        }

        [Fact]
        public void BuildingAHotel_ReturnsItsHousesToTheBank()
        {
            GiveFullSet(PropertyGroup.Brown);
            var brown = board.PropertiesInGroup(PropertyGroup.Brown);
            BuildEvenly(PropertyGroup.Brown, 4);

            int housesBefore = bank.HousesRemaining; // 32 - 8 = 24
            bank.BuildHotel(owner, brown[0], GameConfig.HousesForHotelClassic);

            Assert.Equal(housesBefore + 4, bank.HousesRemaining);
            Assert.Equal(GameConfig.TotalHotels - 1, bank.HotelsRemaining);
            Assert.True(brown[0].HasHotel);
            Assert.Equal(0, brown[0].Houses);
        }

        // ---- Even building --------------------------------------------------

        [Fact]
        public void EvenBuilding_BlocksGettingTwoHousesAhead()
        {
            GiveFullSet(PropertyGroup.Brown);
            var brown = board.PropertiesInGroup(PropertyGroup.Brown);

            Assert.True(bank.BuildHouse(owner, brown[0]));   // 1 vs 0 — allowed
            Assert.False(bank.BuildHouse(owner, brown[0]));  // 2 vs 0 — refused

            string reason;
            bank.CanBuildHouse(owner, brown[0], out reason);
            Assert.Equal("uneven_building", reason);
        }

        [Fact]
        public void Building_RequiresTheWholeColourSet()
        {
            var brown = board.PropertiesInGroup(PropertyGroup.Brown);
            brown[0].Owner = owner;
            owner.Properties.Add(brown[0]); // only one of the two

            string reason;
            Assert.False(bank.CanBuildHouse(owner, brown[0], out reason));
            Assert.Equal("no_full_set", reason);
        }

        [Fact]
        public void Building_IsBlockedWhileAnyPropertyInTheSetIsMortgaged()
        {
            GiveFullSet(PropertyGroup.Brown);
            var brown = board.PropertiesInGroup(PropertyGroup.Brown);
            bank.Mortgage(owner, brown[1]);

            string reason;
            Assert.False(bank.CanBuildHouse(owner, brown[0], out reason));
            Assert.Equal("group_mortgaged", reason);
        }

        [Fact]
        public void Hotel_IsRefusedBeforeEveryPropertyHasFourHouses()
        {
            GiveFullSet(PropertyGroup.Brown);
            var brown = board.PropertiesInGroup(PropertyGroup.Brown);
            BuildEvenly(PropertyGroup.Brown, 3);
            // One street reaches 4, the other stays at 3.
            Assert.True(bank.BuildHouse(owner, brown[0]));
            Assert.Equal(4, brown[0].Houses);
            Assert.Equal(3, brown[1].Houses);

            string reason;
            Assert.False(bank.CanBuildHotel(owner, brown[0], GameConfig.HousesForHotelClassic, out reason));
            Assert.Equal("not_enough_houses", reason);
        }

        [Fact]
        public void DirectHotelUpgrade_IsNotAllowed()
        {
            // GAME_DESIGN §4.3: "Direct hotel upgrade (skipping houses) is NOT allowed."
            GiveFullSet(PropertyGroup.Brown);
            var brown = board.PropertiesInGroup(PropertyGroup.Brown);

            string reason;
            Assert.False(bank.CanBuildHotel(owner, brown[0], GameConfig.HousesForHotelClassic, out reason));
        }

        // ---- Mortgages --------------------------------------------------------

        [Fact]
        public void Mortgage_PaysHalfThePrintedPrice()
        {
            var giza = board.GetSquare(39).Property; // 400 EGP
            giza.Owner = owner;
            owner.Properties.Add(giza);
            int before = owner.Cash;

            Assert.True(bank.Mortgage(owner, giza));

            Assert.Equal(before + 200, owner.Cash);
            Assert.True(giza.IsMortgaged);
        }

        [Fact]
        public void LiftingAMortgage_CostsTheValuePlusTenPercent()
        {
            var giza = board.GetSquare(39).Property; // 400 -> mortgage 200 -> lift 220
            giza.Owner = owner;
            owner.Properties.Add(giza);
            bank.Mortgage(owner, giza);
            int afterMortgage = owner.Cash;

            Assert.True(bank.Unmortgage(owner, giza));

            Assert.Equal(afterMortgage - 220, owner.Cash);
            Assert.False(giza.IsMortgaged);
        }

        [Fact]
        public void Mortgage_IsRefusedWhileThePropertyHasBuildings()
        {
            GiveFullSet(PropertyGroup.Brown);
            var brown = board.PropertiesInGroup(PropertyGroup.Brown);
            bank.BuildHouse(owner, brown[0]);

            Assert.False(bank.Mortgage(owner, brown[0]));
        }

        [Fact]
        public void SecondHotelInAGroup_IsAllowedBesideAnExistingHotel()
        {
            GiveFullSet(PropertyGroup.Brown);
            owner.Cash = 5000;
            var brown = board.PropertiesInGroup(PropertyGroup.Brown);
            for (int i = 0; i < 4; i++) foreach (var p in brown) Assert.True(bank.BuildHouse(owner, p));

            foreach (var p in brown) Assert.True(bank.BuildHotel(owner, p, 4));
        }

        // ---- GO ----------------------------------------------------------------

        [Fact]
        public void PassingGo_Pays200()
        {
            int before = owner.Cash;
            bank.PayGoSalary(owner);
            Assert.Equal(before + GameConfig.GoSalary, owner.Cash);
        }
    }
}
