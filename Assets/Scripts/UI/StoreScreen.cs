using System;
using System.Linq;
using UnityEngine;

namespace BankAlHazz.UI
{
    /// <summary>
    /// The store and the player's own things in one place: helper cards, vehicles,
    /// tables and tickets. Everything costs coins earned by playing.
    /// </summary>
    public class StoreScreen : MonoBehaviour
    {
        /// <summary>The shelf to open first.</summary>
        public static StoreShelf Shelf = StoreShelf.Cards;
        public Action Back;

        private RectTransform stage;
        private float width, noteLeft;
        private string sure, note; // the thing whose price was pressed once, and a line at the bottom

        private void Start() => Build();

        private void Update()
        {
            if (stage != null && Mathf.Abs(((RectTransform)transform).rect.width - width) > 1) Build();
            if (noteLeft > 0 && (noteLeft -= Time.deltaTime) <= 0) { note = null; Build(); }
        }

        private void Build()
        {
            Ui.Clear(transform);
            Ui.Harbour(transform);
            var size = ((RectTransform)transform).rect;
            width = size.width;
            stage = Ui.Node(transform, "store", 0, 0, 1860, 1080);
            int d = Ui.Dir;
            var me = Profile.Mine;

            // balance, gift and the way back
            Ui.Card(stage, 0, 462, 1848, 116, UITheme.Primary600);
            Ui.Btn(stage, Localization.Get("back"), -790 * d, 462, 220, 84, UITheme.Surface, () => Back(), null, .5f, .5f, UITheme.Primary700);
            Ui.Txt(stage, Localization.Get("store"), 740 * d, 464, 330, 90, UITheme.H2, Color.white, TextAnchor.MiddleCenter, true);
            Balance(stage, "icon_coin", Localization.Number(me.Coins), 425 * d, 462, 250);
            Balance(stage, "icon_ticket", me.Tickets.ToString(), 185 * d, 462, 190);
            bool gift = me.GiftReady(Profile.Today);
            Ui.Btn(stage, Localization.Get(gift ? "gift" : "gift_taken"), -290 * d, 462, 620, 84, gift ? UITheme.Gold500 : UITheme.Primary700, () =>
            {
                if (!me.TakeGift(Profile.Today)) return;
                Sfx.Play("win", .7f);
                Tell(Localization.Format("gift_got", Account.DailyCoins, Account.DailyTickets));
            }, "icon_gift", .5f, .5f, gift ? UITheme.Primary900 : UITheme.Primary200);

            // the shelves
            var shelves = new[] { StoreShelf.Cards, StoreShelf.Vehicles, StoreShelf.Themes, StoreShelf.Tickets };
            for (int i = 0; i < 4; i++)
            {
                var shelf = shelves[i];
                bool on = shelf == Shelf;
                Ui.Btn(stage, Localization.Get("shelf_" + shelf), (697 - i * 465) * d, 344, 445, 92, on ? UITheme.Gold500 : UITheme.Surface,
                    () => { Shelf = shelf; sure = note = null; Build(); }, null, .5f, .5f, on ? UITheme.Primary900 : UITheme.Primary700);
            }
            var items = Account.Store.Where(i => i.Shelf == Shelf).ToArray();
            float w = Mathf.Min(420, (1848f - 14 * (items.Length - 1)) / items.Length), step = w + 14;
            for (int i = 0; i < items.Length; i++) Item(items[i], ((items.Length - 1) / 2f - i) * step * d, w);

            Ui.Img(stage, "ui_pill", 0, -482, 1500, 76, note == null ? new Color(1, 1, 1, .92f) : UITheme.Primary700);
            Ui.Txt(stage, note ?? Localization.Get("shelf_" + Shelf + "_about"), 0, -480, 1440, 70, 29, note == null ? UITheme.Primary900 : Color.white, TextAnchor.MiddleCenter, true);
        }

        /// <summary>An amount with its picture on a dark pill.</summary>
        public static void Balance(Transform parent, string icon, string amount, float x, float y, float w, float ax = .5f, float ay = .5f)
        {
            Ui.Img(parent, "ui_pill", x, y, w, 72, UITheme.Primary900, ax, ay);
            Ui.Img(parent, icon, x + (w / 2 - 40) * Ui.Dir, y, 60, 60, null, ax, ay);
            Ui.Txt(parent, amount, x - 28 * Ui.Dir, y + 2, w - 90, 70, 36, Color.white, TextAnchor.MiddleCenter, true, ax, ay);
        }

        private void Item(StoreItem item, float x, float w)
        {
            const float top = 280, h = 716;
            var me = Profile.Mine;
            bool card = item.Shelf == StoreShelf.Cards, ticket = item.Shelf == StoreShelf.Tickets, owned = me.Owns(item.Id);
            bool used = me.Ride == item.Id || me.Look == item.Id;
            var cell = Ui.Node(stage, "item", x, top - h / 2, w, h);
            Ui.Card(cell, 0, 0, w, h, used ? UITheme.Gold500 : UITheme.Surface);
            if (used) Ui.Img(cell, "ui_card", 0, 0, w - 12, h - 12, UITheme.Surface);
            string about = null, name = Localization.Get("item_" + item.Id);
            if (card)
            {
                about = PowerCardView.About(item.Id[0]);
                PowerCardView.Make(cell, item.Id[0], 0, 178, w - 28);
            }
            else
            {
                Ui.Img(cell, "ui_card", 0, 168, w - 34, 330, item.Shelf == StoreShelf.Themes ? UITheme.Board(item.Id) : UITheme.Primary50);
                Ui.Img(cell, "ui_glow", 0, 168, w - 40, 320, new Color(1, 1, 1, .9f));
                if (ticket)
                {
                    int pile = item.Amount == 1 ? 1 : item.Amount == 5 ? 3 : 5;
                    for (int i = 0; i < pile; i++) Ui.Img(cell, "icon_ticket", (i - (pile - 1) / 2f) * 46, 158 + (i % 2) * 34, 190, 190);
                }
                else if (item.Shelf == StoreShelf.Vehicles) Ui.Img(cell, "pawn_" + item.Id, 0, 168, w - 50, 280);
                else
                {
                    Ui.Img(cell, "theme_" + item.Id, 0, 168, 312, 312);
                    if (item.Id == Account.CommonTheme) Ui.Logo(cell, 0, 176, 250, false);
                    Ui.Img(cell, "table_" + item.Id, 0, 26, 270, 124);
                }
                Ui.Txt(cell, name, 0, item.Shelf == StoreShelf.Themes ? -78 : -40, w - 24, 60, 36, UITheme.Primary900, TextAnchor.MiddleCenter, true);
                if (!ticket) about = Localization.Get("item_" + item.Id + "_about");
            }
            if (about != null) Ui.Txt(cell, about, 0, card ? -56 : item.Shelf == StoreShelf.Themes ? -158 : -120, w - 28, 110, 26, UITheme.InkMuted, TextAnchor.MiddleCenter, true);

            // the lower button buys; owned things are chosen with it
            float bw = Mathf.Min(300, w - 26);
            if (!owned)
            {
                bool can = me.Coins >= item.Price, asked = sure == item.Id;
                Ui.Btn(cell, asked ? Localization.Get("sure") : Localization.Number(item.Price), 0, -296, bw, 92, asked ? UITheme.Success : can ? UITheme.Primary600 : UITheme.InkMuted, () => Buy(item), asked ? null : "icon_coin");
            }
            else Ui.Btn(cell, Localization.Get(used ? "in_use" : "use"), 0, -296, bw, 92, used ? UITheme.Gold500 : UITheme.Success, () => { me.Use(item.Id); Profile.Save(); Build(); }, null, .5f, .5f, used ? UITheme.Primary900 : Color.white);
            if (!card) return;
            int have = me.CountOf(item.Id);
            bool packed = me.Packed.Contains(item.Id);
            Ui.Txt(cell, Localization.Format("you_have", have), 0, -132, w - 30, 40, 26, have > 0 ? UITheme.Primary600 : UITheme.InkMuted, TextAnchor.MiddleCenter, true);
            if (have > 0)
                Ui.Btn(cell, Localization.Get(packed ? "packed" : "pack"), 0, -196, bw, 82, packed ? UITheme.Gold500 : UITheme.SurfaceAlt, () =>
                {
                    if (!packed && me.Packed.Length >= PowerCards.MayBring) { Tell(Localization.Get("bag_full")); return; }
                    me.Pack(item.Id);
                    Profile.Save();
                    Build();
                }, null, .5f, .5f, packed ? UITheme.Primary900 : UITheme.Primary700);
        }

        /// <summary>The first press asks, the second pays.</summary>
        private void Buy(StoreItem item)
        {
            if (Profile.Mine.Coins < item.Price) { sure = null; Tell(Localization.Get("few_coins")); return; }
            if (sure != item.Id) { sure = item.Id; Build(); return; }
            sure = null;
            if (!Profile.Mine.Buy(item.Id)) return;
            Sfx.Play("buy");
            Tell(Localization.Get("bought_it"));
        }

        private void Tell(string line)
        {
            note = line;
            noteLeft = 3;
            Profile.Save();
            Build();
        }
    }
}
