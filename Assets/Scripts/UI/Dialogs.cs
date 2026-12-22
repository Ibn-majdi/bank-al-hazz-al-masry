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
        private Text bidText, bidderText;
        private readonly List<GameObject> bidButtons = new List<GameObject>();

        public bool IsOpen => layer != null;

        private RectTransform Open(Action onBackdrop = null)
        {
            Close();
            layer = Ui.Fill(transform, "dialog");
            var dim = Ui.Fill(layer, "dim");
            var img = Ui.Paint(dim, "ui_glow", new Color(.05f, .09f, .2f, .6f));
            img.sprite = null; // plain colour
            if (onBackdrop != null) Ui.Clickable(img, onBackdrop, false);
            else img.raycastTarget = true;
            var body = Ui.Node(layer, "body", 0, 0, 1080, 1920);
            App.Instance.StartCoroutine(Ui.PopIn(body));
            return body;
        }

        public void Close()
        {
            if (layer != null) Destroy(layer.gameObject);
            layer = null;
        }

        // ---- city card -------------------------------------------------------

        private static void CityCard(Transform body, Property p, float y)
        {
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

            float top = y - 178;
            Row(body, top, 1, Localization.Get("price"), p.Price);
            if (p.IsStreet)
            {
                Row(body, top, -1, Localization.Get("house_cost"), p.HouseCost);
                Row(body, top - 39, 1, Localization.Get("rent"), p.RentAtLevel(0, false));
                Row(body, top - 39, -1, Localization.Get("full_set"), p.BaseRent * 2);
                for (int n = 1; n <= 4; n++)
                    Row(body, top - 78 - (n - 1) / 2 * 39, n % 2 == 1 ? 1 : -1, n + " " + Localization.Get("house_n"), p.RentAtLevel(n, false));
                Row(body, top - 156, 1, Localization.Get("hotel"), p.RentAtLevel(0, true));
                Row(body, top - 156, -1, Localization.Get("mortgage_value"), p.MortgageValue);
            }
            else
            {
                Row(body, top, -1, Localization.Get("mortgage_value"), p.MortgageValue);
                Ui.Txt(body, Localization.Get(p.IsTransport ? "transport_rule" : "utility_rule"), 0, top - 100, 620, 120, UITheme.Body, UITheme.Ink);
            }
        }

        private static void Row(Transform body, float y, int side, string label, int value)
        {
            float x = side * 166 * Ui.Dir;
            bool ar = Ui.Dir > 0;
            Ui.Txt(body, label, x, y, 296, 40, 25, UITheme.InkMuted, ar ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft);
            Ui.Txt(body, value.ToString(), x, y, 296, 40, 29, UITheme.Ink, ar ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight, true);
        }

        public void OfferCity(Property p, Player buyer, Action<bool> answer)
        {
            var body = Open();
            CityCard(body, p, 130);
            bool can = buyer.CanAfford(p.Price);
            Ui.Btn(body, can ? Localization.Get("buy") + " " + p.Price : Localization.Get("cant_afford"), 220 * Ui.Dir, -430, 420, 124,
                can ? UITheme.Success : UITheme.InkMuted, () => { if (can) answer(true); }, can ? "icon_coin" : null);
            Ui.Btn(body, Localization.Get("pass"), -220 * Ui.Dir, -430, 400, 124, UITheme.Surface, () => answer(false), null, .5f, .5f, UITheme.Primary700);
        }

        public void ShowCity(Property p, Player viewer, GameManager game, Bank bank, bool canManage, Action changed)
        {
            var body = Open(Close);
            CityCard(body, p, 170);
            string owner = p.Owner == null ? Localization.Get("no_owner") : p.Owner.DisplayName;
            Ui.Txt(body, Localization.Get("owner") + ": " + owner + (p.IsMortgaged ? " - " + Localization.Get("mortgaged") : ""), 0, 670, 900, 60, UITheme.H3, Color.white, TextAnchor.MiddleCenter, true);
            float y = -370;
            if (canManage && p.Owner == viewer)
            {
                Action<bool> then = ok => { if (!ok) return; Sfx.Play(Sfx.Coin); changed(); ShowCity(p, viewer, game, bank, true, changed); };
                string reason;
                var actions = new List<KeyValuePair<string, Func<bool>>>();
                if (bank.CanBuildHotel(viewer, p, game.HousesForHotel, out reason)) actions.Add(new KeyValuePair<string, Func<bool>>("build_hotel", () => bank.BuildHotel(viewer, p, game.HousesForHotel)));
                else if (bank.CanBuildHouse(viewer, p, out reason)) actions.Add(new KeyValuePair<string, Func<bool>>("build_house", () => bank.BuildHouse(viewer, p)));
                if (p.Houses > 0) actions.Add(new KeyValuePair<string, Func<bool>>("sell_house", () => bank.SellHouse(viewer, p)));
                bool groupClear = !p.IsStreet || game.GroupHasNoBuildings(p.Group);
                if (!p.IsMortgaged && groupClear) actions.Add(new KeyValuePair<string, Func<bool>>("mortgage", () => bank.Mortgage(viewer, p)));
                if (p.IsMortgaged && viewer.CanAfford(p.UnmortgageCost)) actions.Add(new KeyValuePair<string, Func<bool>>("unmortgage", () => bank.Unmortgage(viewer, p)));
                for (int i = 0; i < actions.Count; i++)
                {
                    var act = actions[i];
                    float x = actions.Count == 1 ? 0 : (i % 2 == 0 ? 220 : -220) * Ui.Dir;
                    Ui.Btn(body, Localization.Get(act.Key), x, y - i / 2 * 130, 410, 108, act.Key.StartsWith("build") ? UITheme.Success : UITheme.Primary600, () => then(act.Value()));
                }
                y -= (actions.Count + 1) / 2 * 130;
            }
            Ui.Btn(body, Localization.Get("close"), 0, y, 340, 100, UITheme.Surface, Close, null, .5f, .5f, UITheme.Primary700);
        }

        // ---- lists -------------------------------------------------------------

        public void ShowMyCities(Player me, Action<Property> open)
        {
            var body = Open(Close);
            float h = 340 + Mathf.Max(2, (me.Properties.Count + 3) / 4) * 165;
            Ui.Card(body, 0, 0, 1000, h, UITheme.Bg);
            Ui.Txt(body, Localization.Get("my_cities"), 0, h / 2 - 70, 900, 80, UITheme.H2, UITheme.Primary700, TextAnchor.MiddleCenter, true);
            var mine = me.Properties.OrderBy(p => p.IsStreet ? 0 : 1).ThenBy(p => p.Price).ToList();
            if (mine.Count == 0) Ui.Txt(body, Localization.Get("no_cities"), 0, 0, 900, 80, UITheme.H3, UITheme.InkMuted);
            for (int i = 0; i < mine.Count; i++)
            {
                var p = mine[i];
                float x = (354 - i % 4 * 236) * Ui.Dir, y = h / 2 - 215 - i / 4 * 165;
                Ui.Clickable(Ui.Card(body, x, y, 222, 150), () => open(p));
                Ui.Img(body, "ui_tile", x, y + 52, 210, 36, UITheme.Group(p.Group));
                Ui.Txt(body, Localization.Pick(p.NameAr, p.NameEn), x, y + 4, 206, 60, 25, p.IsMortgaged ? UITheme.InkMuted : UITheme.Ink, TextAnchor.MiddleCenter, true);
                if (p.HasHotel) Ui.Img(body, "icon_hotel", x, y - 44, 46, 46);
                for (int n = 0; n < p.Houses; n++) Ui.Img(body, "icon_house", x + (n - (p.Houses - 1) / 2f) * 42, y - 44, 38, 38);
                if (p.IsMortgaged) Ui.Txt(body, Localization.Get("mortgaged"), x, y - 44, 200, 40, 23, UITheme.Danger, TextAnchor.MiddleCenter, true);
            }
            Ui.Btn(body, Localization.Get("close"), 0, -h / 2 + 80, 340, 100, UITheme.Primary600, Close);
        }

        public void ShowScores(List<Player> seats, Player current)
        {
            var body = Open(Close);
            float h = 330 + seats.Count * 190;
            Ui.Card(body, 0, 0, 1000, h, UITheme.Primary600);
            Ui.Card(body, 0, -45, 950, h - 150);
            Ui.Img(body, "face_banker_concept", 390 * Ui.Dir, h / 2 - 20, 170, 170);
            Ui.Txt(body, Localization.Get("scores"), 0, h / 2 - 56, 600, 80, UITheme.H2, Color.white, TextAnchor.MiddleCenter, true);
            for (int i = 0; i < seats.Count; i++) ScoreRow(body, seats[i], h / 2 - 215 - i * 185, seats[i] == current);
            Ui.Btn(body, Localization.Get("close"), 0, -h / 2 + 95, 340, 100, UITheme.Primary600, Close);
        }

        private static void ScoreRow(Transform body, Player p, float y, bool current)
        {
            int d = Ui.Dir;
            var side = d > 0 ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
            Ui.Img(body, "ui_card", 0, y, 890, 168, current ? UITheme.Gold200 : UITheme.SurfaceAlt);
            Ui.Img(body, "ui_circle", 355 * d, y, 144, 144, UITheme.Players[p.SeatIndex]);
            Ui.Img(body, "face_" + p.AvatarId, 355 * d, y, 128, 128);
            Ui.Txt(body, p.DisplayName, 110 * d, y + 34, 300, 60, UITheme.H3, UITheme.Ink, side, true);
            string state = p.IsBankrupt ? Localization.Get("bankrupt") : Localization.Get("cities") + ": " + p.Properties.Count + (p.InJail ? " - " + Localization.Get("in_jail") : "");
            Ui.Txt(body, state, 110 * d, y - 32, 300, 50, UITheme.Body, UITheme.InkMuted, side);
            var other = d > 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
            Ui.Txt(body, Localization.Money(p.Cash), -260 * d, y + 34, 330, 60, 40, UITheme.Primary600, other, true);
            Ui.Txt(body, Localization.Get("net_worth") + " " + p.NetWorth().ToString("N0", System.Globalization.CultureInfo.InvariantCulture), -260 * d, y - 32, 330, 50, UITheme.Caption + 2, UITheme.InkMuted, other);
        }

        // ---- cards ---------------------------------------------------------------

        public void ShowCard(bool chance, string text, Action done)
        {
            var body = Open(done);
            Ui.Img(body, "ui_shadow", 0, 40, 800, 860, new Color(0, 0, .1f, .5f));
            Ui.Img(body, chance ? "chance_card" : "community_card", 0, 60, 780, 830);
            Ui.Txt(body, text, 0, -140, 560, 260, 40, UITheme.Ink, TextAnchor.MiddleCenter, true);
            Ui.Txt(body, Localization.Get("tap_card"), 0, -430, 700, 60, UITheme.Body, Color.white);
        }

        // ---- auction ---------------------------------------------------------------

        public void ShowAuction(Property p, Player me, Action<int> bid, Action withdraw)
        {
            var body = Open();
            bidButtons.Clear();
            Color tint = UITheme.Group(p.Group);
            Ui.Card(body, 0, 0, 960, 1040);
            Ui.Img(body, "ui_card", 0, 430, 960, 180, tint);
            Ui.Txt(body, Localization.Get("auction") + ": " + Localization.Pick(p.NameAr, p.NameEn), 0, 432, 900, 100, UITheme.H2, Color.white, TextAnchor.MiddleCenter, true);
            Ui.Img(body, "money_set", 0, 215, 380, 240);
            Ui.Txt(body, Localization.Get("price") + " " + p.Price, 0, 60, 800, 50, UITheme.Body, UITheme.InkMuted);
            bidText = Ui.Txt(body, "0", 0, -30, 800, 110, 84, UITheme.Primary600, TextAnchor.MiddleCenter, true);
            bidderText = Ui.Txt(body, Localization.Get("no_bids"), 0, -120, 800, 50, UITheme.H3, UITheme.Ink);
            int[] steps = { 10, 50, 100 };
            for (int i = 0; i < 3; i++)
            {
                int step = steps[i];
                bidButtons.Add(Ui.Btn(body, "+" + step, (290 - i * 290) * Ui.Dir, -255, 270, 120, UITheme.Success, () => bid(step)).gameObject);
            }
            bidButtons.Add(Ui.Btn(body, Localization.Get("withdraw"), 0, -410, 420, 108, UITheme.Danger, withdraw).gameObject);
        }

        public void SetBid(int amount, Player bidder, bool myTurn)
        {
            Ui.Set(bidText, amount.ToString());
            Ui.Set(bidderText, bidder == null ? Localization.Get("no_bids") : Localization.Get("highest_bid") + ": " + bidder.DisplayName);
            foreach (var b in bidButtons) b.SetActive(myTurn);
        }

        // ---- end and leave --------------------------------------------------------

        public void ShowWinner(List<Player> seats, Player winner, bool mine, Action again, Action menu)
        {
            var body = Open();
            var order = seats.OrderByDescending(p => p == winner ? int.MaxValue : p.IsBankrupt ? -1 : p.NetWorth()).ToList();
            float h = 690 + order.Count * 185;
            Ui.Card(body, 0, 0, 1000, h);
            Ui.Img(body, "ui_glow", 0, h / 2 - 170, 700, 600, UITheme.Gold500);
            Ui.Img(body, "icon_trophy", 0, h / 2 - 170, 300, 300);
            Ui.Txt(body, mine ? Localization.Get("you_win") : Localization.Get("winner") + ": " + winner.DisplayName, 0, h / 2 - 385, 900, 100, UITheme.H1, UITheme.Primary700, TextAnchor.MiddleCenter, true);
            for (int i = 0; i < order.Count; i++) ScoreRow(body, order[i], h / 2 - 540 - i * 185, order[i] == winner);
            Ui.Btn(body, Localization.Get("play_again"), 220 * Ui.Dir, -h / 2 + 100, 420, 116, UITheme.Primary600, again, "icon_play");
            Ui.Btn(body, Localization.Get("leave"), -230 * Ui.Dir, -h / 2 + 100, 380, 116, UITheme.SurfaceAlt, menu, null, .5f, .5f, UITheme.Primary700);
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
