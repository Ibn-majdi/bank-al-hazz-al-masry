using System.Linq;
using System.Text;
using BankAlHazz;
using Xunit;

namespace BankAlHazz.Tests
{
    public class ArabicShaperTests
    {
        // NFKC folds presentation forms back to plain letters; reversing the
        // clusters must then give the original sentence.
        private static string Unshape(string visual) =>
            string.Concat(visual.Reverse().Select(c => c.ToString().Normalize(NormalizationForm.FormKC)));

        [Theory]
        [InlineData("بنك الحظ المصري")]
        [InlineData("الإسكندرية قلعة قايتباي")]
        [InlineData("أسوان السد العالي")]
        [InlineData("مؤامرة شيء مئة هدى")]
        public void ShapingLosesNoLetters(string text) => Assert.Equal(text, Unshape(ArabicShaper.Shape(text)));

        [Fact]
        public void LettersTakeTheirJoinedForms() // beh initial, noon medial, kaf final
            => Assert.Equal("\uFEDA\uFEE8\uFE91", ArabicShaper.Shape("بنك"));

        [Fact]
        public void DalDoesNotJoinTheNextLetter() // "دب": both isolated
            => Assert.Equal("بد", ArabicShaper.Shape("دب"));

        [Fact]
        public void LamAlefBecomesOneGlyph() => Assert.Equal("\uFEFB", ArabicShaper.Shape("لا"));

        [Fact]
        public void NumbersStayReadable() => Assert.Contains("1,500", ArabicShaper.Shape("رصيدك 1,500 جنيه"));

        [Fact]
        public void SeparateNumbersKeepRightToLeftOrder()
        {
            string s = ArabicShaper.Shape("ادفع 25 100 جنيه");
            Assert.True(s.IndexOf("100") < s.IndexOf("25"));
        }

        [Fact]
        public void BracketsMirror() => Assert.StartsWith("(", ArabicShaper.Shape("بيت (قديم)"));

        [Fact]
        public void EnglishIsUntouched() => Assert.Equal("Roll Dice", ArabicShaper.Shape("Roll Dice"));
    }
}
