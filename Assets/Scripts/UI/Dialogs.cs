using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace BankAlHazz.UI
{
    /// <summary>Everything that opens above the match. One dialog at a time.</summary>
    public class Dialogs : MonoBehaviour
    {
        private RectTransform layer;
        private Text bidText, bidderText, waitText;
        private readonly List<GameObject> bidButtons = new List<GameObject>();

        public bool IsOpen => layer != null;
        public bool IsAuction { get; private set; }

        private RectTransform Open(Action onBackdrop = null)
        {
            Close();
            layer = Ui.Fill(transform, "dialog");
            var dim = Ui.Fill(layer, "dim");
            dim.sizeDelta = new Vector2(900, 600); // also behind the camera hole and the gesture bar
            var img = Ui.Paint(dim, "ui_glow", new Color(.05f, .09f, .2f, .6f));
            img.sprite = null; // plain colour
            if (onBackdrop != null) Ui.Clickable(img, onBackdrop, false);
            else img.raycastTarget = true;
            var body = Ui.Node(layer, "body", 0, 0, 1920, 1080);
            App.Instance.StartCoroutine(Ui.PopIn(body));
            return body;
        }

        public void Close()
        {
            if (layer != null) Destroy(layer.gameObject);
            layer = null;
            IsAuction = false;
        }

        // ---- city card -------------------------------------------------------

        // The card on one side and what to do about it on the other, by the right thumb.
        private const float CardX = -245, SideX = 465;

        private static void CityCard(Transform dialog, Property p)
        {
            const float y = 0;
            var body = Ui.Group(dialog, "city", CardX, 0, 1.06f, .5f, .5f);
            const float w = 860, h = 907;
            Ui.Img(body, "ui_shadow", 0, y - 14, w + 50, h + 40, new Color(0, 0, .1f, .5f));
            Color tint = UITheme.Group(p.Group);

            var window = Ui.Node(body, "window", 0, y + 140, 604, 344);
            window.gameObject.AddComponent<RectMask2D>();
            if (p.NameEn == "Alexandria") Ui.Img(window, "city_art_alexandria", 0, 0, 604, 403);
            else
            {
                Ui.Img(window, "ui_tile", 0, 0, 620, 360, Color.Lerp(tint, Color.white, .55f));
                Ui.Img(window, "ui_glow", 0, 0, 700, 420, new Color(1, 1, 1, .75f));
                if (p.IsStreet)
                {
                    Ui.Img(window, "icon_hotel", 0, 10, 270, 270);
                    Ui.Img(window, "icon_house", -190, -66, 150, 150);
                    Ui.Img(window, "icon_house", 190, -66, 150, 150);
                }
                else Ui.Img(window, p.IsUtility ? "icon_energy" : "icon_map_pin", 0, 0, 270, 270);
            }
            Ui.Img(body, "city_card_frame_open", 0, y, w, h);

            Ui.Img(body, "ui_card", 0, y - 120, 660, 66, tint);
            Ui.Txt(body, Localization.Pick(p.NameAr, p.NameEn), 0, y - 118, 640, 66, 40, Color.white, TextAnchor.MiddleCenter, true);

            // Every number has its name above it, in even columns.
            Action<int, int, int, string, int, bool> cell = (row, column, columns, label, value, strong) =>
            {
                float cw = 640f / columns, x = (320 - cw * (column + .5f)) * Ui.Dir, cy = y - 186 - row * 66;
                Ui.Txt(body, Localization.Get(label), x, cy + 15, cw - 8, 30, 22, UITheme.InkMuted);
                Ui.Txt(body, Localization.Number(value), x, cy - 14, cw - 8, 40, strong ? 34 : 30, strong ? UITheme.Primary600 : UITheme.Ink, TextAnchor.MiddleCenter, true);
            };
            if (p.IsStreet)
            {
                cell(0, 0, 3, "price", p.Price, true);
                cell(0, 1, 3, "house_cost", p.HouseCost, true);
                cell(0, 2, 3, "mortgage_value", p.MortgageValue, true);
                Ui.Img(body, "ui_tile", 0, y - 218, 620, 3, UITheme.Line);
                cell(1, 0, 4, "land_rent", p.RentAtLevel(0, false), false);
                cell(1, 1, 4, "set_rent", p.BaseRent * 2, false);
                cell(1, 2, 4, "houses_1", p.RentAtLevel(1, false), false);
                cell(1, 3, 4, "houses_2", p.RentAtLevel(2, false), false);
                cell(2, 0, 3, "houses_3", p.RentAtLevel(3, false), false);
                cell(2, 1, 3, "houses_4", p.RentAtLevel(4, false), false);
                cell(2, 2, 3, "hotel", p.RentAtLevel(0, true), false);
            }
            else
            {
                cell(0, 0, 2, "price", p.Price, true);
                cell(0, 1, 2, "mortgage_value", p.MortgageValue, true);
                Ui.Img(body, "ui_tile", 0, y - 218, 620, 3, UITheme.Line);
                Ui.Txt(body, Localization.Get("rent"), 0, y - 246, 600, 36, 24, UITheme.InkMuted);
                Ui.Txt(body, Localization.Get(p.IsTransport ? "transport_rule" : "utility_rule"), 0, y - 300, 610, 90, UITheme.Body, UITheme.Ink, TextAnchor.MiddleCenter, true);
            }
        }

        public void OfferCity(Property p, Player buyer, int price, Action<bool> answer)
        {
            var body = Open();
            CityCard(body, p);
            bool can = buyer.CanAfford(price);
            Ui.Btn(body, can ? Localization.Format("buy_for", Localization.Number(price)) : Localization.Get("cant_afford"), SideX, 80, 470, 136,
                can ? UITheme.Success : UITheme.InkMuted, () => { if (can) answer(true); }, can ? "icon_coin" : null).gameObject.name = "do-b";
            if (price < p.Price) PowerCardView.Make(body, PowerCards.HalfPrice, SideX, 320, 230);
            Ui.Btn(body, Localization.Get("pass"), SideX, -90, 470, 124, UITheme.Surface, () => answer(false), null, .5f, .5f, UITheme.Primary700);
        }

        /// <summary>What the owner may do with a property now, in the letters of MatchAction.</summary>
        public string Actions(Property p, Player owner, GameManager game, Bank bank)
        {
            string can = "", reason;
            if (bank.CanBuildHotel(owner, p, game.HousesForHotel, out reason)) can += "t";
            else if (bank.CanBuildHouse(owner, p, out reason)) can += "h";
            if (p.Houses > 0 || p.HasHotel) can += "x";
            if (!p.IsMortgaged && (!p.IsStreet || game.GroupHasNoBuildings(p.Group))) can += "m";
            if (game.CanAuction(owner, p)) can += MatchAction.OpenAtHalf;
            if (p.IsMortgaged && owner.CanAfford(p.UnmortgageCost)) can += "u";
            return can;
        }

        public void ShowCity(Property p, Player viewer, GameManager game, Bank bank, bool canManage, Action<char> act)
        {
            var body = Open(Close);
            CityCard(body, p);
            string owner = p.Owner == null ? Localization.Get("no_owner") : p.Owner.DisplayName;
            Ui.Txt(body, Localization.Get("owner") + ": " + owner + (p.IsMortgaged ? " - " + Localization.Get("mortgaged") : ""), SideX, 330, 470, 130, UITheme.H3, Color.white, TextAnchor.MiddleCenter, true);
            float y = 170;
            string actions = canManage && p.Owner == viewer ? Actions(p, viewer, game, bank) : "";
            for (int i = 0; i < actions.Length; i++)
            {
                char what = actions[i];
                string key = what == 'h' ? "build_house" : what == 't' ? "build_hotel" : what == 'x' ? (p.HasHotel ? "sell_hotel" : "sell_house") : what == 'm' ? "mortgage" : what == MatchAction.OpenAtHalf ? "hold_auction" : "unmortgage";
                Ui.Btn(body, Localization.Get(key), SideX, y - i * 132, 430, 112, what == 'h' || what == 't' ? UITheme.Success : UITheme.Primary600, () => act(what)).gameObject.name = "do-" + what + "-" + p.NameEn;
            }
            y -= actions.Length * 132;
            Ui.Btn(body, Localization.Get("close"), SideX, y, 340, 100, UITheme.Surface, Close, null, .5f, .5f, UITheme.Primary700).gameObject.name = "close";
        }

        // ---- lists -------------------------------------------------------------

        public void ShowMyCities(Player me, Action<Property> open)
        {
            var body = Open(Close);
            float h = 175 + Mathf.Max(2, (me.Properties.Count + 5) / 6) * 165;
            Ui.Card(body, 0, 0, 1500, h, UITheme.Bg);
            Ui.Txt(body, Localization.Get("my_cities"), 0, h / 2 - 66, 900, 80, UITheme.H2, UITheme.Primary700, TextAnchor.MiddleCenter, true);
            Ui.Btn(body, Localization.Get("close"), -600 * Ui.Dir, h / 2 - 68, 240, 88, UITheme.Primary600, Close).gameObject.name = "close";
            var mine = me.Properties.OrderBy(p => p.IsStreet ? 0 : 1).ThenBy(p => p.Price).ToList();
            if (mine.Count == 0) Ui.Txt(body, Localization.Get("no_cities"), 0, 0, 900, 80, UITheme.H3, UITheme.InkMuted);
            for (int i = 0; i < mine.Count; i++)
            {
                var p = mine[i];
                float x = (605 - i % 6 * 242) * Ui.Dir, y = h / 2 - 212 - i / 6 * 165;
                Ui.Clickable(Ui.Card(body, x, y, 222, 150), () => open(p)).gameObject.name = "city-" + p.NameEn;
                Ui.Img(body, "ui_tile", x, y + 52, 210, 36, UITheme.Group(p.Group));
                Ui.Txt(body, Localization.Pick(p.NameAr, p.NameEn), x, y + 4, 206, 60, 25, p.IsMortgaged ? UITheme.InkMuted : UITheme.Ink, TextAnchor.MiddleCenter, true);
                if (p.HasHotel) Ui.Img(body, "icon_hotel", x, y - 44, 46, 46);
                for (int n = 0; n < p.Houses; n++) Ui.Img(body, "icon_house", x + (n - (p.Houses - 1) / 2f) * 42, y - 44, 38, 38);
                if (p.IsMortgaged) Ui.Txt(body, Localization.Get("mortgaged"), x, y - 44, 200, 40, 23, UITheme.Danger, TextAnchor.MiddleCenter, true);
            }
        }

        public void ShowScores(List<Player> seats, Player current)
        {
            var body = Open(Close);
            float h = 175 + seats.Count * 184;
            Ui.Card(body, 0, 0, 1000, h, UITheme.Primary600);
            Ui.Card(body, 0, -58, 950, h - 160);
            Ui.Img(body, "face_banker_concept", 400 * Ui.Dir, h / 2 - 36, 170, 170);
            Ui.Txt(body, Localization.Get("scores"), 0, h / 2 - 64, 500, 80, UITheme.H2, Color.white, TextAnchor.MiddleCenter, true);
            Ui.Btn(body, Localization.Get("close"), -365 * Ui.Dir, h / 2 - 66, 220, 84, UITheme.Surface, Close, null, .5f, .5f, UITheme.Primary700).gameObject.name = "close";
            for (int i = 0; i < seats.Count; i++) ScoreRow(body, seats[i], h / 2 - 242 - i * 184, seats[i] == current);
        }

        private static void ScoreRow(Transform body, Player p, float y, bool current)
        {
            int d = Ui.Dir;
            var side = d > 0 ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
            Ui.Img(body, "ui_card", 0, y, 890, 168, current ? UITheme.Gold200 : UITheme.SurfaceAlt);
            Ui.Img(body, "ui_circle", 355 * d, y, 144, 144, UITheme.Players[p.SeatIndex]);
            LiveFace.Make(body, p.AvatarId, 355 * d, y, 128, p.Outfit);
            Ui.Txt(body, p.DisplayName, 110 * d, y + 34, 300, 60, UITheme.H3, UITheme.Ink, side, true);
            string state = p.IsBankrupt ? Localization.Get("bankrupt") : Localization.Get("cities") + ": " + p.Properties.Count + (p.InJail ? " - " + Localization.Get("in_jail") : "");
            Ui.Txt(body, state, 110 * d, y - 32, 300, 50, UITheme.Body, UITheme.InkMuted, side);
            var other = d > 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
            Ui.Txt(body, Localization.Money(p.Cash), -260 * d, y + 34, 330, 60, 40, UITheme.Primary600, other, true);
            Ui.Txt(body, Localization.Get("net_worth") + ": " + Localization.Number(p.NetWorth()), -260 * d, y - 32, 330, 50, UITheme.Caption + 2, UITheme.InkMuted, other);
        }

        // ---- helper cards ------------------------------------------------------------

        /// <summary>
        /// The player's helper cards. canUse says whether a choice is allowed now;
        /// ahead names the square so many steps away.
        /// </summary>
        public void ShowHand(Player me, bool myChoice, Func<string, bool> canUse, Func<int, string> ahead, Action<string> use)
        {
            var body = Open(Close);
            Ui.Node(body, "hand", 0, 0, 0, 0);
            int n = me.Cards.Length;
            float step = 330, wide = Mathf.Max(1000, n * step + 90);
            Ui.Card(body, 0, 0, wide, 800, UITheme.Bg);
            Ui.Txt(body, Localization.Get("my_cards"), 0, 340, 600, 80, UITheme.H2, UITheme.Primary700, TextAnchor.MiddleCenter, true);
            Ui.Btn(body, Localization.Get("close"), -(wide / 2 - 150) * Ui.Dir, 340, 220, 84, UITheme.Primary600, Close).gameObject.name = "close";
            Ui.Txt(body, Localization.Get(n == 0 ? "no_cards" : "one_card"), 0, -350, wide - 80, 60, 30, UITheme.InkMuted, TextAnchor.MiddleCenter, true);
            for (int i = 0; i < n; i++)
            {
                char card = me.Cards[i];
                string choice = MatchAction.Card + card;
                bool can = myChoice && canUse(card == PowerCards.Steps ? choice + 1 : choice);
                float x = ((n - 1) / 2f - i) * step * Ui.Dir;
                PowerCardView.Make(body, card, x, 105, 290, !can);
                Ui.Txt(body, PowerCardView.About(card), x, -118, 300, 110, 27, UITheme.Ink, TextAnchor.MiddleCenter, true);
                Ui.Btn(body, Localization.Get("use"), x, -245, 260, 96, can ? UITheme.Success : UITheme.InkMuted, () =>
                {
                    if (!can) return;
                    if (card == PowerCards.Steps) ShowSteps(ahead, use); else use(choice);
                }).gameObject.name = "use-" + card;
            }
        }

        private void ShowSteps(Func<int, string> ahead, Action<string> use)
        {
            var body = Open(Close);
            Ui.Node(body, "hand", 0, 0, 0, 0);
            Ui.Card(body, 0, 0, 1500, 620, UITheme.Bg);
            Ui.Txt(body, Localization.Get("choose_steps"), 0, 230, 1000, 80, UITheme.H2, UITheme.Primary700, TextAnchor.MiddleCenter, true);
            for (int i = 1; i <= 6; i++)
            {
                int steps = i;
                float x = (595 - (i - 1) * 238) * Ui.Dir;
                Ui.Clickable(Ui.Card(body, x, 0, 222, 300), () => use(MatchAction.Card + PowerCards.Steps + steps)).gameObject.name = "step-" + steps;
                Ui.Img(body, "dice_" + i, x, 45, 150, 150);
                Ui.Txt(body, ahead(i), x, -85, 206, 90, 27, UITheme.Ink, TextAnchor.MiddleCenter, true);
            }
            Ui.Btn(body, Localization.Get("close"), 0, -235, 300, 92, UITheme.Primary600, Close).gameObject.name = "close";
        }

        // ---- cards ---------------------------------------------------------------

        public void ShowCard(bool luck, string text, Action done)
        {
            var body = Open(done);
            Ui.Img(body, "ui_shadow", 0, 40, 800, 860, new Color(0, 0, .1f, .5f));
            Ui.Img(body, luck ? "community_card" : "court_card", 0, 60, 780, 830);
            Ui.Txt(body, text, 0, -140, 560, 260, 40, UITheme.Ink, TextAnchor.MiddleCenter, true);
            Ui.Img(body, "ui_pill", 0, -432, 420, 68, UITheme.Primary700);
            Ui.Txt(body, Localization.Get("tap_card"), 0, -430, 700, 60, UITheme.Body, Color.white);
        }

        // ---- auction ---------------------------------------------------------------

        /// <summary>The seller names the price the auction opens at.</summary>
        public void AskOpening(Property p, Action<char> open)
        {
            var body = Open(Close);
            Ui.Card(body, 0, 0, 1300, 620, UITheme.Bg);
            Ui.Img(body, "ui_card", 0, 240, 1300, 140, UITheme.Group(p.Group));
            Ui.Txt(body, Localization.Get("auction") + ": " + Localization.Pick(p.NameAr, p.NameEn), 0, 242, 1200, 100, UITheme.H2, Color.white, TextAnchor.MiddleCenter, true);
            Ui.Txt(body, Localization.Get("opening_ask"), 0, 128, 1200, 70, UITheme.H3, UITheme.Ink, TextAnchor.MiddleCenter, true);
            char[] ways = { MatchAction.OpenAtHalf, MatchAction.OpenAtPrice, MatchAction.OpenHigh };
            for (int i = 0; i < ways.Length; i++)
            {
                char how = ways[i];
                float x = (410 - i * 410) * Ui.Dir;
                Ui.Btn(body, Localization.Format("money", Localization.Number(GameManager.OpeningPrice(p, how))), x, -42, 300, 124, UITheme.Success, () => open(how)).gameObject.name = "open-" + how;
                Ui.Txt(body, Localization.Get("opening_" + how), x, -132, 380, 44, 27, UITheme.InkMuted, TextAnchor.MiddleCenter, true);
            }
            Ui.Btn(body, Localization.Get("close"), 0, -230, 300, 92, UITheme.Primary600, Close).gameObject.name = "close";
        }

        public void ShowAuction(Property p, Player seller, Action<int> bid, Action withdraw)
        {
            var body = Open();
            IsAuction = true;
            bidButtons.Clear();
            Color tint = UITheme.Group(p.Group);
            // What is sold on one side, the bidding on the other.
            Ui.Card(body, 0, 0, 1400, 860);
            Ui.Img(body, "ui_card", 0, 350, 1400, 160, tint);
            Ui.Txt(body, Localization.Get("auction") + ": " + Localization.Pick(p.NameAr, p.NameEn), 0, 352, 1300, 100, UITheme.H2, Color.white, TextAnchor.MiddleCenter, true);
            Ui.Img(body, "money_set", -390, 40, 500, 320);
            Ui.Txt(body, Localization.Get("price") + ": " + Localization.Format("money", Localization.Number(p.Price)), -390, -200, 520, 60, UITheme.H3, UITheme.InkMuted, TextAnchor.MiddleCenter, true);
            Ui.Txt(body, Localization.Get("seller") + ": " + seller.DisplayName, -390, -270, 520, 60, UITheme.H3, UITheme.Primary700, TextAnchor.MiddleCenter, true);
            bidText = Ui.Txt(body, "0", 270, 175, 760, 120, 96, UITheme.Primary600, TextAnchor.MiddleCenter, true);
            bidderText = Ui.Txt(body, Localization.Get("no_bids"), 270, 75, 760, 50, UITheme.H3, UITheme.Ink);
            int[] steps = { 10, 50, 100 };
            for (int i = 0; i < 3; i++)
            {
                int step = steps[i];
                bidButtons.Add(Ui.Btn(body, "+" + step, 270 + (250 - i * 250) * Ui.Dir, -70, 235, 124, UITheme.Success, () => bid(step)).gameObject);
                bidButtons[i].name = "bid-" + step;
            }
            waitText = Ui.Txt(body, "", 270, -170, 760, 60, UITheme.H3, UITheme.InkMuted);
            bidButtons.Add(Ui.Btn(body, Localization.Get("withdraw"), 270, -290, 420, 108, UITheme.Danger, withdraw).gameObject);
        }

        public void SetBid(int amount, Player bidder, bool myTurn, string waiting)
        {
            if (!IsAuction) return;
            Ui.Set(waitText, waiting ?? "");
            Ui.Set(bidText, Localization.Number(amount));
            Ui.Set(bidderText, bidder == null ? Localization.Get("no_bids") : Localization.Get("highest_bid") + ": " + bidder.DisplayName);
            foreach (var b in bidButtons) b.SetActive(myTurn);
        }

        // ---- end and leave --------------------------------------------------------

        public void ShowWinner(List<Player> seats, Player winner, bool mine, int coins, string againKey, Action again, Action menu)
        {
            var body = Open();
            var order = seats.OrderByDescending(p => p == winner ? int.MaxValue : p.IsBankrupt ? -1 : p.NetWorth()).ToList();
            float half = 400 * Ui.Dir;
            Ui.Card(body, 0, 0, 1640, 860);
            Ui.Img(body, "ui_glow", half * 1.27f, 190, 640, 560, UITheme.Gold500);
            Ui.Img(body, "icon_trophy", half * 1.27f, 210, 320, 320);
            Ui.Txt(body, mine ? Localization.Get("you_win") : Localization.Get("winner") + ": " + winner.DisplayName, half * 1.27f, coins > 0 ? 20 : -45, 540, 160, UITheme.H1 - 8, UITheme.Primary700, TextAnchor.MiddleCenter, true);
            if (coins > 0) StoreScreen.Balance(body, "icon_coin", "+" + Localization.Number(coins), half * 1.27f, -83, 260);
            Ui.Btn(body, Localization.Get(againKey), half * 1.27f, -195, 440, 124, UITheme.Primary600, again, "icon_play");
            Ui.Btn(body, Localization.Get("leave"), half * 1.27f, -335, 380, 108, UITheme.SurfaceAlt, menu, null, .5f, .5f, UITheme.Primary700);
            var rows = Ui.Group(body, "rows", -half * .82f, 0, 1, .5f, .5f);
            for (int i = 0; i < order.Count; i++) ScoreRow(rows, order[i], (order.Count - 1) * 95 - i * 190, order[i] == winner);
        }

        /// <summary>The end of the training lesson.</summary>
        public void ShowTrained(Action free, Action match, Action menu)
        {
            var body = Open();
            Ui.Card(body, 0, 0, 1240, 760);
            Ui.Img(body, "ui_glow", 0, 330, 520, 420, UITheme.Gold500);
            Ui.Img(body, "face_banker_concept", 0, 320, 230, 230);
            Ui.Txt(body, Localization.Get("tr_done"), 0, 160, 1100, 80, UITheme.H1 - 8, UITheme.Primary700, TextAnchor.MiddleCenter, true);
            Ui.Txt(body, Localization.Get("tr_done_about"), 0, 34, 1080, 160, UITheme.H3, UITheme.Ink);
            Ui.Btn(body, Localization.Get("tr_free"), 0, -130, 620, 130, UITheme.Success, free, "icon_house").gameObject.name = "free";
            Ui.Btn(body, Localization.Get("tr_match"), 215 * Ui.Dir, -280, 400, 108, UITheme.Primary600, match, "icon_dice");
            Ui.Btn(body, Localization.Get("tr_menu"), -215 * Ui.Dir, -280, 400, 108, UITheme.SurfaceAlt, menu, null, .5f, .5f, UITheme.Primary700);
        }

        public void AskLeave(Action leave)
        {
            var body = Open(Close);
            Ui.Card(body, 0, 0, 860, 420);
            Ui.Txt(body, Localization.Get("leave_q"), 0, 90, 780, 100, UITheme.H2, UITheme.Ink, TextAnchor.MiddleCenter, true);
            Ui.Btn(body, Localization.Get("stay"), 200 * Ui.Dir, -90, 370, 112, UITheme.Primary600, Close);
            Ui.Btn(body, Localization.Get("leave"), -200 * Ui.Dir, -90, 370, 112, UITheme.Danger, leave);
        }
    }
}
