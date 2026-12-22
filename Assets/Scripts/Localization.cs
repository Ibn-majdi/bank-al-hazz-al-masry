using System.Collections.Generic;
using UnityEngine;

namespace BankAlHazz
{
    public enum Language { Arabic, English }

    /// <summary>
    /// Arabic + English UI strings. Amounts are identical in both languages;
    /// only the wording changes. Arabic UI must use an RTL layout.
    /// Add new strings here — never hard-code UI text in gameplay scripts.
    /// </summary>
    public static class Localization
    {
        public static Language Current = Language.Arabic;

        private sealed class LocalizedString
        {
            public string Ar;
            public string En;
            public LocalizedString(string ar, string en) { Ar = ar; En = en; }
        }

        private static readonly Dictionary<string, LocalizedString> strings =
            new Dictionary<string, LocalizedString>
            {
                { "app_name", new LocalizedString("بنك الحظ المصري", "Bank Al-Hazz Al-Masry") },
                { "play", new LocalizedString("العب", "Play") },
                { "solo", new LocalizedString("فردي ضد الكمبيوتر", "Solo vs AI") },
                { "online", new LocalizedString("أونلاين", "Online") },
                { "create_room", new LocalizedString("إنشاء روم", "Create Room") },
                { "join_room", new LocalizedString("دخول روم", "Join Room") },
                { "room_code", new LocalizedString("كود الروم", "Room Code") },
                { "invite", new LocalizedString("دعوة", "Invite") },
                { "roll_dice", new LocalizedString("ارمِ الزهر", "Roll Dice") },
                { "buy", new LocalizedString("شراء", "Buy") },
                { "auction", new LocalizedString("مزاد", "Auction") },
                { "pass", new LocalizedString("تمرير", "Pass") },
                { "trade", new LocalizedString("تبديل", "Trade") },
                { "mortgage", new LocalizedString("رهن", "Mortgage") },
                { "unmortgage", new LocalizedString("فك الرهن", "Lift Mortgage") },
                { "build_house", new LocalizedString("ابنِ بيت", "Build House") },
                { "build_hotel", new LocalizedString("ابنِ فندق", "Build Hotel") },
                { "end_turn", new LocalizedString("إنهاء الدور", "End Turn") },
                { "bankrupt", new LocalizedString("أفلست!", "Bankrupt!") },
                { "winner", new LocalizedString("الفائز", "Winner") },
                { "net_worth", new LocalizedString("صافي الثروة", "Net Worth") },
                { "cash", new LocalizedString("النقد", "Cash") },
                { "go_to_jail", new LocalizedString("اذهب إلى السجن", "Go to Jail") },
                { "get_out_jail_free", new LocalizedString("اخرج من السجن مجاناً", "Get Out of Jail Free") },
                { "chance", new LocalizedString("فرصة", "Chance") },
                { "community_chest", new LocalizedString("صندوق المجتمع", "Community Chest") },
                { "time_left", new LocalizedString("الوقت المتبقي", "Time Left") },
                { "your_turn", new LocalizedString("دورك", "Your Turn") },
                { "waiting", new LocalizedString("بانتظار اللاعبين…", "Waiting for players…") },
                { "banker", new LocalizedString("البنك", "Banker") },
                { "bicycle", new LocalizedString("بسكلتة", "Bicycle") },
                { "car", new LocalizedString("عربية", "Car") },
                { "luxury_car", new LocalizedString("عربية فاخرة", "Luxury Car") },
                { "scooter", new LocalizedString("سكوتر كهرباء", "Electric Scooter") },
                { "tuktuk", new LocalizedString("توك توك", "Tuk-Tuk") },
                { "subtitle", new LocalizedString("محافظات", "Governorates") },
                { "opponents", new LocalizedString("عدد المنافسين", "Opponents") },
                { "board_size", new LocalizedString("عدد الخانات", "Board squares") },
                { "match_time", new LocalizedString("وقت الماتش بالدقيقة", "Match minutes") },
                { "your_character", new LocalizedString("شخصيتك", "Your character") },
                { "start_match", new LocalizedString("ابدأ اللعب", "Start") },
                { "soon", new LocalizedString("قريبًا", "Soon") },
                { "you", new LocalizedString("أنت", "You") },
                { "computer", new LocalizedString("كمبيوتر", "Computer") },
                { "roll_again", new LocalizedString("دوبل! ارمِ تاني", "Doubles! Roll again") },
                { "my_cities", new LocalizedString("مدني", "My cities") },
                { "scores", new LocalizedString("السكور", "Scores") },
                { "price", new LocalizedString("السعر", "Price") },
                { "rent", new LocalizedString("الإيجار", "Rent") },
                { "full_set", new LocalizedString("المجموعة كاملة", "Full set") },
                { "house_n", new LocalizedString("بيت", "house") },
                { "hotel", new LocalizedString("فندق", "Hotel") },
                { "house_cost", new LocalizedString("سعر البيت", "House cost") },
                { "owner", new LocalizedString("المالك", "Owner") },
                { "no_owner", new LocalizedString("البنك", "Bank") },
                { "sell_house", new LocalizedString("بيع بيت", "Sell house") },
                { "close", new LocalizedString("إغلاق", "Close") },
                { "no_cities", new LocalizedString("لسه ما اشتريتش مدن", "No cities yet") },
                { "cities", new LocalizedString("مدن", "Cities") },
                { "cant_afford", new LocalizedString("رصيدك مش كفاية", "Not enough cash") },
                { "highest_bid", new LocalizedString("أعلى سعر", "Highest bid") },
                { "no_bids", new LocalizedString("مفيش مزايدات لسه", "No bids yet") },
                { "withdraw", new LocalizedString("انسحاب", "Withdraw") },
                { "pay_fine", new LocalizedString("ادفع 50 واخرج", "Pay 50 and leave") },
                { "use_card", new LocalizedString("استعمل كارت الخروج", "Use exit card") },
                { "in_jail", new LocalizedString("في السجن", "In jail") },
                { "play_again", new LocalizedString("ماتش جديد", "New match") },
                { "leave_q", new LocalizedString("تخرج من الماتش؟", "Leave the match?") },
                { "leave", new LocalizedString("خروج", "Leave") },
                { "stay", new LocalizedString("أكمل اللعب", "Keep playing") },
                { "turn_of", new LocalizedString("الدور على {0}", "{0} is playing") },
                { "rolled", new LocalizedString("{0} رمى {1}", "{0} rolled {1}") },
                { "bought", new LocalizedString("{0} اشترى {1}", "{0} bought {1}") },
                { "paid_to", new LocalizedString("{0} دفع {1} إلى {2}", "{0} paid {1} to {2}") },
                { "got", new LocalizedString("{0} استلم {1}", "{0} received {1}") },
                { "jailed", new LocalizedString("{0} دخل السجن", "{0} went to jail") },
                { "stays", new LocalizedString("{0} لسه في السجن", "{0} stays in jail") },
                { "left_jail", new LocalizedString("{0} خرج من السجن", "{0} left jail") },
                { "went_bankrupt", new LocalizedString("{0} أفلس وخرج", "{0} is bankrupt") },
                { "auction_won", new LocalizedString("{0} كسب المزاد على {1}", "{0} won the auction for {1}") },
                { "auction_none", new LocalizedString("{0} رجعت للبنك", "{0} stays with the Bank") },
                { "last_round", new LocalizedString("آخر جولة", "Last round") },
                { "transport_rule", new LocalizedString("25 ثم 50 ثم 100 ثم 200 حسب عدد المواصلات", "25, 50, 100, 200 by transports owned") },
                { "utility_rule", new LocalizedString("4 أضعاف الزهر، أو 10 لو معاك الاتنين", "4x the dice, or 10x with both") },
                { "mortgage_value", new LocalizedString("قيمة الرهن", "Mortgage value") },
                { "mortgaged", new LocalizedString("مرهونة", "Mortgaged") },
                { "you_win", new LocalizedString("كسبت!", "You win!") },
                { "tap_card", new LocalizedString("دوس للمتابعة", "Tap to continue") },
                { "built", new LocalizedString("{0} بنى في مدنه", "{0} built in their cities") },
                { "rolled_you", new LocalizedString("رميت {1}", "You rolled {1}") },
                { "bought_you", new LocalizedString("اشتريت {1}", "You bought {1}") },
                { "paid_to_you", new LocalizedString("دفعت {1} إلى {2}", "You paid {1} to {2}") },
                { "got_you", new LocalizedString("استلمت {1}", "You received {1}") },
                { "jailed_you", new LocalizedString("دخلت السجن", "You went to jail") },
                { "stays_you", new LocalizedString("لسه في السجن", "You stay in jail") },
                { "left_jail_you", new LocalizedString("خرجت من السجن", "You left jail") },
                { "went_bankrupt_you", new LocalizedString("أفلست", "You are bankrupt") },
                { "auction_won_you", new LocalizedString("كسبت المزاد على {1}", "You won the auction for {1}") },
                { "plane", new LocalizedString("طيارة خاصة", "Private Plane") },
            };

        public static string Get(string key)
        {
            LocalizedString pair;
            if (strings.TryGetValue(key, out pair))
                return Current == Language.Arabic ? pair.Ar : pair.En;
            return key;
        }

        public static string Format(string key, params object[] args) => string.Format(Get(key), args);

        public static string Pick(string ar, string en) => Current == Language.Arabic ? ar : en;

        /// <summary>Format money identically in both languages: "1,500 ج.م" / "1,500 EGP".</summary>
        public static string Money(int amount)
        {
            string formatted = amount.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
            return Current == Language.Arabic ? $"{formatted} ج.م" : $"{formatted} EGP";
        }
    }
}
