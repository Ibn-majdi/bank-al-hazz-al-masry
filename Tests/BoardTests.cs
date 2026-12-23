using System.Linq;
using BankAlHazz;
using Xunit;

namespace BankAlHazz.Tests
{
    /// <summary>
    /// Board layout rules from GAME_DESIGN.md §4.2.
    /// The board sizes 28 / 32 / 40 are a decided feature (CLAUDE.md:
    /// "حجم البورد يختاره صاحب الروم: 28 / 32 / 40 خانة").
    /// </summary>
    public class BoardTests
    {
        private static Board NewBoard(int size)
        {
            var board = new Board();
            board.Build(size);
            return board;
        }

        [Fact]
        public void Classic40_HasExactly40Squares()
        {
            Assert.Equal(40, NewBoard(40).Size);
        }

        [Theory]
        [InlineData(28)]
        [InlineData(32)]
        public void SmallerBoards_HaveTheSizeTheyAreAskedFor(int size)
        {
            // A board called "32 squares" must have 32 squares. Dropping whole
            // colour groups is HOW we shrink it, not an excuse for the count to
            // come out wrong.
            Assert.Equal(size, NewBoard(size).Size);
        }

        [Theory]
        [InlineData(28)]
        [InlineData(32)]
        [InlineData(40)]
        public void EveryBoard_KeepsTheFourCorners(int size)
        {
            var types = NewBoard(size).Squares.Select(s => s.Type).ToList();
            Assert.Contains(SquareType.Go, types);
            Assert.Contains(SquareType.Jail, types);
            Assert.Contains(SquareType.FreeParking, types);
            Assert.Contains(SquareType.Lounge, types);
        }

        [Theory]
        [InlineData(28)]
        [InlineData(32)]
        [InlineData(40)]
        public void EveryBoard_KeepsAllTransportsAndUtilities(int size)
        {
            var squares = NewBoard(size).Squares;
            Assert.Equal(4, squares.Count(s => s.Property != null && s.Property.IsTransport));
            Assert.Equal(2, squares.Count(s => s.Property != null && s.Property.IsUtility));
        }

        [Theory]
        [InlineData(28)]
        [InlineData(32)]
        [InlineData(40)]
        public void EveryBoard_IsIndexedContiguouslyFromZero(int size)
        {
            // Movement is modular arithmetic over Index; a gap breaks the board.
            var squares = NewBoard(size).Squares;
            for (int i = 0; i < squares.Count; i++)
                Assert.Equal(i, squares[i].Index);
        }

        [Theory]
        [InlineData(28)]
        [InlineData(32)]
        [InlineData(40)]
        public void EveryBoard_NeverSplitsAColourGroup(int size)
        {
            // GAME_DESIGN §4.2: smaller boards remove WHOLE colour groups only.
            // A group must therefore be present in full or absent entirely.
            var board = NewBoard(size);
            var full = NewBoard(40);

            foreach (PropertyGroup group in System.Enum.GetValues(typeof(PropertyGroup)))
            {
                if (group == PropertyGroup.None) continue;
                int onFull = full.PropertiesInGroup(group).Count;
                int onThis = board.PropertiesInGroup(group).Count;
                Assert.True(onThis == 0 || onThis == onFull,
                    $"Group {group} is split on the {size} board: {onThis} of {onFull} streets.");
            }
        }

        [Fact]
        public void GoIsAlwaysIndexZero()
        {
            Assert.Equal(SquareType.Go, NewBoard(40).GetSquare(0).Type);
        }

        [Fact]
        public void GetSquare_WrapsAroundInBothDirections()
        {
            var board = NewBoard(40);
            Assert.Equal(board.GetSquare(0).Index, board.GetSquare(40).Index);
            Assert.Equal(39, board.GetSquare(-1).Index);
        }
    
        [Theory]
        [InlineData(28)]
        [InlineData(32)]
        [InlineData(40)]
        public void CornersSitExactlyOnTheCorners(int size)
        {
            var b = new Board();
            b.Build(size);
            Assert.Equal(SquareType.Go, b.GetSquare(0).Type);
            Assert.Equal(SquareType.Jail, b.GetSquare(size / 4).Type);
            Assert.Equal(SquareType.FreeParking, b.GetSquare(size / 2).Type);
            Assert.Equal(SquareType.Lounge, b.GetSquare(size * 3 / 4).Type);
        }

        [Theory]
        [InlineData(28)]
        [InlineData(32)]
        [InlineData(40)]
        public void EverySideHasOneCardSquareAndEachCourtFacesALuckSquare(int size)
        {
            var b = NewBoard(size);
            int side = size / 4;
            var cards = b.Squares.Where(q => q.Type == SquareType.Luck || q.Type == SquareType.Court).ToList();
            Assert.Equal(new[] { 0, 1, 2, 3 }, cards.Select(q => q.Index / side));
            Assert.Equal(2, cards.Count(q => q.Type == SquareType.Luck));
            foreach (var q in cards)
            {
                // straight across the board: the same distance from the ends, counted from the other side
                int across = (q.Index / side + 2) % 4 * side + side - q.Index % side;
                Assert.NotEqual(q.Type, b.GetSquare(across).Type);
                Assert.Contains(b.GetSquare(across), cards);
            }
            Assert.Single(b.Squares, q => q.Type == SquareType.Jail);
        }
    }
}
