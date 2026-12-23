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
                { "create_room", new LocalizedString("اعمل روم", "Create a room") },
                { "join_room", new LocalizedString("ادخل بكود", "Join with a code") },
                { "room_code", new LocalizedString("كود الروم", "Room Code") },
                { "invite", new LocalizedString("دعوة", "Invite") },
                { "roll_dice", new LocalizedString("ارمِ الزهر", "Roll the dice") },
                { "buy", new LocalizedString("شراء", "Buy") },
                { "auction", new LocalizedString("مزاد", "Auction") },
                { "pass", new LocalizedString("تمرير", "Pass") },
                { "trade", new LocalizedString("تبديل", "Trade") },
                { "mortgage", new LocalizedString("رهن", "Mortgage") },
                { "unmortgage", new LocalizedString("فك الرهن", "Lift Mortgage") },
                { "build_house", new LocalizedString("ابنِ بيت", "Build House") },
                { "build_hotel", new LocalizedString("ابنِ فندق", "Build Hotel") },
                { "end_turn", new LocalizedString("إنهاء الدور", "End Turn") },
                { "bankrupt", new LocalizedString("أفلس", "Bankrupt") },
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
                { "rolled", new LocalizedString("{0} رمى الزهر", "{0} rolled the dice") },
                { "bought", new LocalizedString("{0} اشترى {1}", "{0} bought {1}") },
                { "paid_to", new LocalizedString("{0} دفع إلى {1}", "{0} paid {1}") },
                { "got", new LocalizedString("{0} استلم من البنك", "The Bank paid {0}") },
                { "jailed", new LocalizedString("{0} دخل السجن", "{0} went to jail") },
                { "stays", new LocalizedString("{0} لسه في السجن", "{0} stays in jail") },
                { "left_jail", new LocalizedString("{0} خرج من السجن", "{0} left jail") },
                { "went_bankrupt", new LocalizedString("{0} أفلس وخرج", "{0} is bankrupt") },
                { "auction_won", new LocalizedString("{0} كسب المزاد على {1}", "{0} won the auction for {1}") },
                { "auction_none", new LocalizedString("{1} فضلت مع البنك", "{1} stays with the Bank") },
                { "last_round", new LocalizedString("آخر جولة", "Last round") },
                { "transport_rule", new LocalizedString("25 ثم 50 ثم 100 ثم 200 حسب عدد المواصلات", "25, 50, 100, 200 by transports owned") },
                { "utility_rule", new LocalizedString("4 أضعاف الزهر، أو 10 لو معاك الاتنين", "4x the dice, or 10x with both") },
                { "mortgage_value", new LocalizedString("قيمة الرهن", "Mortgage value") },
                { "mortgaged", new LocalizedString("مرهونة", "Mortgaged") },
                { "you_win", new LocalizedString("كسبت!", "You win!") },
                { "tap_card", new LocalizedString("دوس للمتابعة", "Tap to continue") },
                { "built_you", new LocalizedString("بنيت في مدنك", "You built in your cities") },
                { "built", new LocalizedString("{0} بنى في مدنه", "{0} built in their cities") },
                { "rolled_you", new LocalizedString("رميت الزهر", "You rolled the dice") },
                { "bought_you", new LocalizedString("اشتريت {1}", "You bought {1}") },
                { "paid_to_you", new LocalizedString("دفعت إلى {1}", "You paid {1}") },
                { "got_you", new LocalizedString("استلمت من البنك", "The Bank paid you") },
                { "jailed_you", new LocalizedString("دخلت السجن", "You went to jail") },
                { "stays_you", new LocalizedString("لسه في السجن", "You stay in jail") },
                { "left_jail_you", new LocalizedString("خرجت من السجن", "You left jail") },
                { "went_bankrupt_you", new LocalizedString("أفلست", "You are bankrupt") },
                { "auction_won_you", new LocalizedString("كسبت المزاد على {1}", "You won the auction for {1}") },
                { "built_in", new LocalizedString("{0} بنى في {1}", "{0} built in {1}") },
                { "built_in_you", new LocalizedString("بنيت في {1}", "You built in {1}") },
                { "sold_in", new LocalizedString("{0} باع مبنى في {1}", "{0} sold a building in {1}") },
                { "sold_in_you", new LocalizedString("بعت مبنى في {1}", "You sold a building in {1}") },
                { "mortgaged_it", new LocalizedString("{0} رهن {1}", "{0} mortgaged {1}") },
                { "mortgaged_it_you", new LocalizedString("رهنت {1}", "You mortgaged {1}") },
                { "freed_it", new LocalizedString("{0} فك رهن {1}", "{0} lifted the mortgage on {1}") },
                { "freed_it_you", new LocalizedString("فكيت رهن {1}", "You lifted the mortgage on {1}") },
                { "paid_me", new LocalizedString("{0} دفع لك", "{0} paid you") },
                { "choose_character", new LocalizedString("اختار شخصيتك", "Choose your character") },
                { "land_rent", new LocalizedString("أرض فاضية", "Land only") },
                { "set_rent", new LocalizedString("المجموعة", "Full set") },
                { "player", new LocalizedString("لاعب", "Player") },
                { "settings", new LocalizedString("إعدادات الماتش", "Match settings") },
                { "players", new LocalizedString("اللاعبين", "Players") },
                { "leave_room", new LocalizedString("اخرج من الروم", "Leave the room") },
                { "or", new LocalizedString("أو", "or") },
                { "money", new LocalizedString("{0} ج.م", "{0} EGP") },
                { "buy_for", new LocalizedString("اشترِ بـ {0} ج.م", "Buy for {0} EGP") },
                { "latest", new LocalizedString("آخر الأحداث", "Latest") },
                { "no_news", new LocalizedString("أول ما اللعب يبدأ، كل حاجة هتظهر هنا", "Everything that happens will show here") },
                { "houses_1", new LocalizedString("بيت واحد", "1 house") },
                { "houses_2", new LocalizedString("بيتين", "2 houses") },
                { "houses_3", new LocalizedString("3 بيوت", "3 houses") },
                { "houses_4", new LocalizedString("4 بيوت", "4 houses") },
                { "your_name", new LocalizedString("اسمك", "Your name") },
                { "no_name", new LocalizedString("دوس واكتب اسمك", "Tap to type your name") },
                { "need_name", new LocalizedString("اكتب اسمك الأول", "Type your name first") },
                { "online_hint", new LocalizedString("العب مع أصحابك: واحد يعمل روم، والباقي يدخلوا بالكود", "Play with friends: one creates a room, the others join with its code") },
                { "type_code", new LocalizedString("اكتب كود الروم", "Type the room code") },
                { "join", new LocalizedString("ادخل", "Join") },
                { "back", new LocalizedString("رجوع", "Back") },
                { "copy", new LocalizedString("انسخ", "Copy") },
                { "copied", new LocalizedString("اتنسخ", "Copied") },
                { "share", new LocalizedString("ابعت لأصحابك", "Send to friends") },
                { "share_text", new LocalizedString("تعالى العب معايا بنك الحظ المصري! كود الروم: {0}", "Play Bank Al-Hazz Al-Masry with me! Room code: {0}") },
                { "empty_seat", new LocalizedString("مكان فاضي", "Free seat") },
                { "host_tag", new LocalizedString("صاحب الروم", "Host") },
                { "computers", new LocalizedString("لاعبين كمبيوتر", "Computer players") },
                { "need_two", new LocalizedString("محتاجين لاعب كمان على الأقل", "At least one more player is needed") },
                { "wait_start", new LocalizedString("مستنيين صاحب الروم يبدأ", "Waiting for the host to start") },
                { "connecting", new LocalizedString("بنوصل...", "Connecting...") },
                { "return_match", new LocalizedString("ارجع لآخر روم", "Return to my last room") },
                { "wait_player", new LocalizedString("مستنيين {0}", "Waiting for {0}") },
                { "sent", new LocalizedString("ثانية واحدة...", "One second...") },
                { "back_to_room", new LocalizedString("ارجع للروم", "Back to the room") },
                { "computer_plays", new LocalizedString("{0} فصل، والكمبيوتر بيلعب مكانه", "{0} is away, the computer plays for them") },
                { "came_back", new LocalizedString("{0} رجع", "{0} is back") },
                { "p_reconnecting", new LocalizedString("النت ضعيف، بنحاول نوصل تاني", "Weak connection, trying again") },
                { "p_host_gone", new LocalizedString("صاحب الروم فصل، مستنيينه يرجع", "The host is away, waiting for them") },
                { "e_network", new LocalizedString("مفيش نت، أو الخدمة مش بترد", "No internet, or the service is not answering") },
                { "e_not_found", new LocalizedString("مفيش روم بالكود ده", "No room has this code") },
                { "e_full", new LocalizedString("الروم مليانة", "This room is full") },
                { "e_already", new LocalizedString("انت جوه الروم ده فعلًا، دوس «ارجع لآخر روم»", "You are already in this room: use Return to my last room") },
                { "e_started", new LocalizedString("الماتش بدأ من غيرك", "The match has already started") },
                { "e_busy", new LocalizedString("محاولات كتير، استنى شوية", "Too many tries, wait a little") },
                { "e_closed", new LocalizedString("الروم اتقفلت", "The room was closed") },
                { "e_other", new LocalizedString("حصلت مشكلة، جرّب تاني", "Something went wrong, try again") },
                { "say_turn", new LocalizedString("يلا بينا!|دوري!|ركزوا معايا|الزهر عندي", "Here we go!|My turn!|Watch this|Dice, please") },
                { "say_bought", new LocalizedString("مبروك عليّا!|دي بقت بتاعتي!|صفقة حلوة", "Mine now!|Great deal!|Lovely place") },
                { "say_got", new LocalizedString("الله!|رزق وجه|حلو أوي", "Nice!|Lucky me|Love it") },
                { "say_paid", new LocalizedString("آه يا فلوسي!|ليه كده؟|هعوضها", "My money!|Oh no|I will win it back") },
                { "say_jailed", new LocalizedString("مظلوم والله!|لا بقى!", "It was not me!|Oh come on!") },
                { "say_double", new LocalizedString("دوبل! كمان مرة|الحظ معايا", "Doubles! Again|Luck is with me") },
                { "say_win", new LocalizedString("كسبت!|أنا الأول!", "I won!|Number one!") },
                { "bank_hello", new LocalizedString("أهلًا بيكم في البنك!|نورتوا البنك!", "Welcome to the bank!|Good to see you!") },
                { "bank_sold", new LocalizedString("مبروك يا فندم!|تمام، العقد جاهز|اختيار ممتاز", "Congratulations!|The deed is yours|Excellent choice") },
                { "bank_pays", new LocalizedString("اتفضل فلوسك|عد فلوسك كويس|من البنك ليك", "Here is your money|Count it well|From the bank to you") },
                { "bank_takes", new LocalizedString("الدفع هنا لو سمحت|شكرًا، وصلت|حق البنك", "Pay here, please|Thank you|The bank thanks you") },
                { "bank_auction", new LocalizedString("مزاد! مين يزود؟|نبدأ المزاد", "Auction! Who bids?|Let the auction begin") },
                { "plane", new LocalizedString("طيارة خاصة", "Private Plane") },
            };

        public static string Get(string key)
        {
            LocalizedString pair;
            if (strings.TryGetValue(key, out pair))
                return Current == Language.Arabic ? pair.Ar : pair.En;
            return key;
        }

        /// <summary>One of several ways to say the same thing (separated by |), taking turns.</summary>
        public static string Line(string key)
        {
            var lines = Get(key).Split('|');
            return lines[lineTurn++ % lines.Length];
        }
        private static int lineTurn;

        public static string Number(int amount) => amount.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);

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
