using System.Collections.Generic;

namespace BankAlHazz
{
    /// <summary>"The court": fines, taxes and cases. Every card costs the player.</summary>
    public class CourtDeck : CardDeck
    {
        private static readonly EventCard[] All =
        {
            new EventCard("مخالفة سرعة على الدائري: ادفع 50 جنيه", "Speeding on the ring road: pay 50 EGP", CardEffect.Pay, 50),
            new EventCard("كسرت إشارة: ادفع 100 جنيه", "You ran a red light: pay 100 EGP", CardEffect.Pay, 100),
            new EventCard("ركنت في الممنوع واتكلبشت العربية: ادفع 75 جنيه", "No parking here, and the car is clamped: pay 75 EGP", CardEffect.Pay, 75),
            new EventCard("ضرايب متأخرة: ادفع 150 جنيه", "Late taxes: pay 150 EGP", CardEffect.Pay, 150),
            new EventCard("ضريبة عقارية: ادفع 40 جنيه عن كل بيت و115 عن كل فندق", "Property tax: pay 40 EGP per house, 115 per hotel", CardEffect.Repairs, 40, 115),
            new EventCard("مخالفات مباني: ادفع 25 جنيه عن كل بيت و100 عن كل فندق", "Building violations: pay 25 EGP per house, 100 per hotel", CardEffect.Repairs, 25, 100),
            new EventCard("خسرت قضية تعويض: ادفع 50 جنيه لكل لاعب", "You lost a damages case: pay 50 EGP to each player", CardEffect.PayEach, 50),
            new EventCard("أتعاب المحامي: ادفع 100 جنيه", "Your lawyer's bill: pay 100 EGP", CardEffect.Pay, 100),
            new EventCard("مصاريف المحكمة: ادفع 50 جنيه", "Court fees: pay 50 EGP", CardEffect.Pay, 50),
            new EventCard("رخصتك منتهية: ادفع 75 جنيه", "Your licence has expired: pay 75 EGP", CardEffect.Pay, 75),
            new EventCard("كسرت إزاز الجيران: ادفع 50 جنيه", "You broke the neighbours' window: pay 50 EGP", CardEffect.Pay, 50),
            new EventCard("فاتورة كهربا متأخرة: ادفع 100 جنيه", "An overdue electricity bill: pay 100 EGP", CardEffect.Pay, 100),
            new EventCard("غرامة رمي زبالة في الشارع: ادفع 25 جنيه", "Littering fine: pay 25 EGP", CardEffect.Pay, 25),
            new EventCard("المحكمة حكمت: روح السجن", "The court has ruled: go to jail", CardEffect.GoToJail),
        };

        public override IReadOnlyList<EventCard> Cards => All;
    }
}
