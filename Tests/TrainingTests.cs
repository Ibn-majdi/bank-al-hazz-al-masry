using System;
using System.Collections.Generic;
using System.Linq;
using BankAlHazz;
using Xunit;

namespace BankAlHazz.Tests
{
    public class TrainingTests
    {
        private readonly Board board = new Board();
        private readonly Dice dice = new Dice();
        private readonly Bank bank = new Bank();
        private readonly GameManager game = new GameManager();
        private readonly Training training = new Training();

        private void Start(int seed)
        {
            game.Initialize(board, bank, dice, new LuckDeck(), new CourtDeck(), new Auction(), new Trade());
            game.StartMatch(new List<Player> { new Player(), new Player { SeatIndex = 1, IsAI = true } }, Training.Minutes, Training.BoardSize, seed);
        }

        [Fact]
        public void TheSeedLetsThePlayerStartAndGivesPlainCards()
        {
            Start(Training.Seed);
            Assert.Equal(0, game.CurrentPlayer.SeatIndex);
            var luck = new LuckDeck(); var court = new CourtDeck();
            luck.Reset(Training.Seed); court.Reset(Training.Seed + 1);
            Assert.Equal(CardEffect.Collect, luck.Draw().Effect);
            Assert.Equal(CardEffect.Pay, court.Draw().Effect);
        }

        [Fact]
        public void TheDiceFallAsEachLessonNeeds()
        {
            int throws = 0;
            for (; training.Now != null; training.Next())
            {
                int seed = training.DiceSeed();
                Assert.Equal(training.Now.Die1 == 0, seed == 0);
                if (seed == 0) continue;
                dice.SetSeed(seed);
                dice.Roll();
                Assert.Equal(training.Now.Die1, dice.Die1);
                Assert.Equal(training.Now.Die2, dice.Die2);
                throws++;
            }
            Assert.True(throws > 5);
            Assert.True(training.JustFinished);
        }

        [Fact]
        public void OnlyTheLessonsOwnChoiceIsAccepted()
        {
            Assert.True(training.Accepts(MatchAction.Roll));
            Assert.False(training.Accepts(MatchAction.End));
            while (training.Now.Choice != MatchAction.Bid) training.Next();
            Assert.True(training.Accepts(MatchAction.Bid + "50"));
            Assert.False(training.Accepts(MatchAction.OutOfAuction));
            while (training.Now != null) training.Next();
            Assert.True(training.Accepts(MatchAction.End));
        }

        [Fact]
        public void EveryTextExistsInBothLanguages()
        {
            for (; training.Now != null; training.Next())
                if (training.Now.Mine)
                    foreach (var l in new[] { Language.Arabic, Language.English })
                    {
                        Localization.Current = l;
                        Assert.NotEqual(training.Now.Text, Localization.Get(training.Now.Text));
                    }
            Localization.Current = Language.Arabic;
        }

        [Fact]
        public void PracticeGivesWholeColoursAndMoney()
        {
            Start(Training.Seed);
            training.Free(game.Players[0], game.Players[1], board);
            foreach (var group in Training.Groups)
                foreach (var p in board.PropertiesInGroup(group)) Assert.Same(game.Players[0], p.Owner);
            Assert.Equal(Training.FreeCash, game.Players[0].Cash);
            Assert.True(bank.CanBuildHouse(game.Players[0], board.PropertiesInGroup(Training.Groups[0])[0], out _));
        }
    }

    public class TurnClockTests
    {
        private readonly GameManager game = new GameManager();

        private void Start(int minutes)
        {
            game.Initialize(new Board(), new Bank(), new Dice(), new LuckDeck(), new CourtDeck(), new Auction(), new Trade());
            game.ExternalTurnControl = true;
            game.StartMatch(new List<Player> { new Player(), new Player { SeatIndex = 1 } }, minutes, 40, 5);
        }

        private void Pass(float seconds)
        {
            UnityEngine.Time.deltaTime = seconds;
            typeof(GameManager).GetMethod("Update", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(game, null);
            UnityEngine.Time.deltaTime = 0;
        }

        [Theory]
        [InlineData(15)]
        [InlineData(60)]
        public void EveryMatchGivesThirtySeconds(int minutes)
        {
            Start(minutes);
            Assert.Equal(30f, game.TurnTimerSeconds);
            Assert.Equal(30f, game.TurnTimeRemaining);
        }

        [Fact]
        public void TheClockRunsOnlyWhileSomebodyChooses()
        {
            Start(30);
            float match = game.MatchTimeRemaining;
            Pass(4);
            Assert.Equal(30f, game.TurnTimeRemaining);
            Assert.Equal(match - 4, game.MatchTimeRemaining);
            game.TurnClockRunning = true;
            Pass(4);
            Assert.Equal(26f, game.TurnTimeRemaining);
            game.TurnClockRunning = false;
            game.RollDice(); // the throw does not give the time back
            Assert.Equal(26f, game.TurnTimeRemaining);
        }

        [Fact]
        public void TrainingHasNoClock()
        {
            Start(60);
            game.ClocksStopped = game.TurnClockRunning = true;
            float match = game.MatchTimeRemaining;
            Pass(100);
            Assert.Equal(30f, game.TurnTimeRemaining);
            Assert.Equal(match, game.MatchTimeRemaining);
        }
    }
}
