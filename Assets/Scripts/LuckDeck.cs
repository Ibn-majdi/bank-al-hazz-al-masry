using System.Collections.Generic;

namespace BankAlHazz
{
    /// <summary>"Your luck": gifts, prizes and achievements. Every card is good for the player.</summary>
    public class LuckDeck : CardDeck
    {
        private static readonly EventCard[] All =
        {
            new EventCard("عيدية من العيلة: خد 100 جنيه", "Eid money from the family: collect 100 EGP", CardEffect.Collect, 100),
            new EventCard("عيد ميلادك: خد 25 جنيه من كل لاعب", "It is your birthday: collect 25 EGP from each player", CardEffect.CollectFromEach, 25),
            new EventCard("كروت معايدة من صحابك: خد 50 جنيه", "Greeting cards from your friends: collect 50 EGP", CardEffect.Collect, 50),
            new EventCard("كسبت مسابقة رمضان: خد 200 جنيه", "You won the Ramadan quiz: collect 200 EGP", CardEffect.Collect, 200),
            new EventCard("كسبت ماراثون القاهرة: خد 150 جنيه", "You won the Cairo marathon: collect 150 EGP", CardEffect.Collect, 150),
            new EventCard("طلعت الأول على دفعتك: خد 150 جنيه", "You came first in your class: collect 150 EGP", CardEffect.Collect, 150),
            new EventCard("إنجاز: مشروعك الصغير نجح، خد 200 جنيه", "Achievement: your small business took off, collect 200 EGP", CardEffect.Collect, 200),
            new EventCard("نقوط فرحك: خد 50 جنيه من كل لاعب", "Wedding gifts: collect 50 EGP from each player", CardEffect.CollectFromEach, 50),
            new EventCard("مكافأة من الشغل: خد 100 جنيه", "A bonus from work: collect 100 EGP", CardEffect.Collect, 100),
            new EventCard("قبضت الجمعية: خد 150 جنيه", "Your savings circle paid out: collect 150 EGP", CardEffect.Collect, 150),
            new EventCard("أرباح شهادات البنك: خد 75 جنيه", "Interest on your savings: collect 75 EGP", CardEffect.Collect, 75),
            new EventCard("رجّعت محفظة لصاحبها وكافأك: خد 50 جنيه", "You returned a lost wallet: collect 50 EGP", CardEffect.Collect, 50),
            new EventCard("كسبت سحب السوبر ماركت: خد 100 جنيه", "You won the supermarket draw: collect 100 EGP", CardEffect.Collect, 100),
            new EventCard("طريقك أخضر: روح للبداية وخد المرتب", "Green lights all the way: go to GO and take your salary", CardEffect.AdvanceToGo),
        };

        public override IReadOnlyList<EventCard> Cards => All;
    }
}
