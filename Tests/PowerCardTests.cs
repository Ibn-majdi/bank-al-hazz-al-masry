using System.Collections.Generic;
using System.Linq;
using BankAlHazz;
using Xunit;

namespace BankAlHazz.Tests
{
    public class PowerCardTests
    {
        private readonly Board board = new Board();
        private readonly Dice dice = new Dice();
        private readonly GameManager game = new GameManager();
        private readonly Player p, other;

        public PowerCardTests()
        {
            game.Initialize(board, new Bank(), dice, new LuckDeck(), new CourtDeck(), new Auction(), new Trade());
            game.StartMatch(new List<Player> { new Player(), new Player { SeatIndex = 1 } }, 60, 40);
            p = game.CurrentPlayer;
            other = game.Players.First(q => q != p);
            p.Cards = other.Cards = PowerCards.All;
        }

        private Property At(int steps) => board.GetSquare(p.Position + steps).Property;

        [Fact]
        public void StepsMoveExactlyThatFarAndTakeTheRoll()
        {
            Assert.False(game.PlayCard(PowerCards.Steps, 7));
            Assert.True(game.PlayCard(PowerCards.Steps, 3));
            Assert.Equal(3, p.Position);
            Assert.False(game.CanRoll);
            Assert.DoesNotContain(PowerCards.Steps, p.Cards);
        }

        [Fact]
        public void OnlyOneCardInATurn()
        {
            Assert.True(game.PlayCard(PowerCards.Shield));
            Assert.False(game.PlayCard(PowerCards.HalfPrice));
            game.EndTurn(); game.EndTurn();
            Assert.True(game.PlayCard(PowerCards.HalfPrice));
        }

        [Fact]
        public void AShieldCancelsOneRent()
        {
            other.BuyProperty(At(3), 0);
            p.Shielded = true;
            int before = p.Cash, theirs = other.Cash;
            game.PlayCard(PowerCards.Steps, 3);
            Assert.Equal(before, p.Cash);
            Assert.Equal(theirs, other.Cash);
            Assert.False(p.Shielded);
            Assert.Contains(game.Events, e => e.Kind == GameEventKind.Power && e.Power == PowerCards.Shield);
        }

        [Fact]
        public void DoubleRentIsPaidOnce()
        {
            var city = At(3);
            other.BuyProperty(city, 0);
            other.EarnsDouble = true;
            int before = p.Cash;
            game.PlayCard(PowerCards.Steps, 3);
            Assert.Equal(before - 2 * city.BaseRent, p.Cash);
            Assert.False(other.EarnsDouble);
        }

        [Fact]
        public void HalfPriceIsForTheNextPurchaseFromTheBank()
        {
            p.BuysAtHalf = true;
            game.PlayCard(PowerCards.Steps, 3);
            int before = p.Cash, price = At(0).Price;
            Assert.True(game.TryBuyCurrentProperty());
            Assert.Equal(before - (price + 1) / 2, p.Cash);
            Assert.False(p.BuysAtHalf);
        }

        [Fact]
        public void RollAgainWorksOnlyAfterRolling()
        {
            Assert.False(game.PlayCard(PowerCards.RollAgain));
            while (game.CanRoll) game.RollDice();
            if (p.InJail || p.IsBankrupt) return;
            Assert.True(game.PlayCard(PowerCards.RollAgain));
            Assert.True(game.CanRoll);
        }

        [Fact]
        public void TheKeyOpensOnlyAJail()
        {
            Assert.False(game.PlayCard(PowerCards.JailKey));
            game.SendToJail(p);
            Assert.False(game.PlayCard(PowerCards.Steps, 2));
            Assert.True(game.PlayCard(PowerCards.JailKey));
            Assert.False(p.InJail);
            game.EndTurn();
            Assert.NotSame(p, game.CurrentPlayer);
            game.EndTurn();
            Assert.Same(p, game.CurrentPlayer); // the turn is not missed
        }

        [Fact]
        public void PhonesNoticeWhenTheirCardsDiffer()
        {
            int before = game.Fingerprint();
            p.Cards = "s";
            Assert.NotEqual(before, game.Fingerprint());
        }

        [Fact]
        public void EveryoneIsDealtTheSameNumberAndTheComputerKeepsUp()
        {
            var seats = new List<Player> { new Player(), new Player(), new Player { IsAI = true } };
            PowerCards.Deal(seats, new[] { "sgk", "", "" }, 5);
            Assert.Equal(new[] { 4, 2, 4 }, seats.Select(s => s.Cards.Length));
            Assert.EndsWith("sg", seats[0].Cards);
            var again = new List<Player> { new Player(), new Player(), new Player { IsAI = true } };
            PowerCards.Deal(again, new[] { "sgk", "", "" }, 5);
            Assert.Equal(seats.Select(s => s.Cards), again.Select(s => s.Cards));
        }

        [Theory]
        [InlineData("ks", true)]
        [InlineData("kg4", true)]
        [InlineData("kg", false)]
        [InlineData("ks1", false)]
        [InlineData("k", false)]
        [InlineData("kz", false)]
        [InlineData("h12", false)]
        public void CardChoicesAreRead(string choice, bool good) => Assert.Equal(good, MatchAction.IsCard(choice, out _, out _));

        [Fact]
        public void APlanCarriesVehiclesAndCardsAndRefusesInventedOnes()
        {
            var plan = new MatchPlan { Seed = 3 };
            plan.Seats.Add(new SeatPlan { Id = "a", Name = "منى", Avatar = "x", Vehicle = "limousine", Cards = "sg" });
            plan.Seats.Add(new SeatPlan { IsAI = true, Avatar = "y", Vehicle = "rocket", Cards = "sssszz" });
            var read = MatchPlan.Decode(plan.Encode());
            Assert.Equal("limousine", read.Seats[0].Vehicle);
            Assert.Equal("sg", read.Seats[0].Cards);
            Assert.Equal("bicycle", read.Seats[1].Vehicle);
            Assert.Equal("ss", read.Seats[1].Cards);
        }
    }

    public class AccountTests
    {
        [Fact]
        public void ARoomPlaysOnTheFirstCityThemeInItOrTheCommonOne()
        {
            var plan = new MatchPlan();
            plan.Seats.Add(new SeatPlan { Id = "a" }); plan.Seats.Add(new SeatPlan { Id = "b" }); plan.Seats.Add(new SeatPlan { Id = "c" });
            Assert.Equal("general", plan.Theme);
            plan.Seats[2].Theme = "cairo"; plan.Seats[1].Theme = "alexandria";
            Assert.Equal("alexandria", MatchPlan.Decode(plan.Encode()).Theme);
            plan.Seats[1].Theme = "moon"; // invented by another phone
            Assert.Equal("cairo", MatchPlan.Decode(plan.Encode()).Theme);
        }

        [Fact]
        public void BuyingTakesTheCoinsAndUsesTheThing()
        {
            var a = new Account();
            Assert.False(a.Buy("private_jet"));
            Assert.True(a.Buy("scooter"));
            Assert.Equal(Account.FirstCoins - 600, a.Coins);
            Assert.Equal("scooter", a.Ride);
            Assert.False(a.Buy("scooter"));
            a.Use("private_jet");
            Assert.Equal("scooter", a.Ride);
            a.Use("bicycle");
            Assert.Equal("bicycle", a.Ride);
        }

        [Fact]
        public void EverythingIsKeptAndNonsenseIsANewAccount()
        {
            var a = new Account();
            Assert.False(a.Buy("aswan")); a.Buy("k"); a.Pack("k"); a.Pack("s"); a.TakeGift(20000); a.Enter(77, "k", true);
            var b = Account.Decode(a.Encode());
            Assert.Equal(a.Encode(), b.Encode());
            Assert.Equal("general", b.Look);
            Assert.False(b.GiftReady(20000));
            Assert.True(b.GiftReady(20001));
            foreach (string bad in new[] { null, "", "1|x", "9|1|1|||||||", "1|-5|-5|zz|q|rocket|gold|sssss|x|y|z" }) Assert.True(Account.Decode(bad).Coins >= 0);
            Assert.Equal("general", Account.Decode("1|5|5|zz|q|rocket|gold|sssss|x|y|z").Look);
            Assert.Equal("", Account.Decode("1|5|5|zz|q|rocket|gold|sssss|x|y|z").Packed);
        }

        [Fact]
        public void AtMostTwoOwnedCardsArePacked()
        {
            var a = new Account(); // owns s and g
            a.Pack("k"); Assert.Equal("", a.Packed);
            a.Pack("s"); a.Pack("g"); a.Buy("k"); a.Pack("k");
            Assert.Equal("sg", a.Packed);
            a.Pack("s");
            Assert.Equal("g", a.Packed);
        }

        [Fact]
        public void AMatchIsPaidOnceAndUnusedCardsComeBack()
        {
            var a = new Account();
            a.Pack("s"); a.Pack("g");
            int tickets = a.Tickets, coins = a.Coins;
            a.Enter(9, "sg", true); a.Enter(9, "sg", true); // the second time is coming back after a lost connection
            Assert.Equal(tickets - 1, a.Tickets);
            Assert.Equal(0, a.CountOf("s") + a.CountOf("g"));
            Assert.Equal("", a.Packed);
            Assert.Equal(0, a.Finish(8, 60, true, false, "sg", "sg"));
            Assert.Equal(480, a.Finish(9, 60, true, false, "sg", "xg"));
            Assert.Equal(0, a.Finish(9, 60, true, false, "sg", "xg"));
            Assert.Equal(coins + 480, a.Coins);
            Assert.Equal(0, a.CountOf("s"));
            Assert.Equal(1, a.CountOf("g"));
        }
    }
}
