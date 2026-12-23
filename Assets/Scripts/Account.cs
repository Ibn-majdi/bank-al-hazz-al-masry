using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BankAlHazz
{
    public enum StoreShelf { Cards, Vehicles, Themes, Tickets }

    public class StoreItem
    {
        public string Id;
        public StoreShelf Shelf;
        public int Price, Amount = 1;
    }

    /// <summary>
    /// What a player has between matches: coins, tickets, helper cards, vehicles and
    /// city themes. It is kept on the phone only, so nothing here may be sold for real
    /// money before the balance moves to a server.
    /// </summary>
    public class Account
    {
        /// <summary>The theme with the game's own logo, played when nobody has a city theme.</summary>
        public const string CommonTheme = "general";
        public const int DailyCoins = 150, DailyTickets = 1, FirstCoins = 1000, FirstTickets = 5;

        public static readonly StoreItem[] Store =
        {
            Item("s", StoreShelf.Cards, 150), Item("d", StoreShelf.Cards, 200), Item("x", StoreShelf.Cards, 150),
            Item("a", StoreShelf.Cards, 250), Item("g", StoreShelf.Cards, 250), Item("k", StoreShelf.Cards, 100),
            Item("bicycle", StoreShelf.Vehicles, 0), Item("scooter", StoreShelf.Vehicles, 600), Item("tuktuk", StoreShelf.Vehicles, 1200),
            Item("car", StoreShelf.Vehicles, 2000), Item("limousine", StoreShelf.Vehicles, 4500), Item("private_jet", StoreShelf.Vehicles, 8000),
            Item(CommonTheme, StoreShelf.Themes, 0), Item("alexandria", StoreShelf.Themes, 1500), Item("cairo", StoreShelf.Themes, 1500), Item("aswan", StoreShelf.Themes, 1500),
            Item("ticket_1", StoreShelf.Tickets, 100), Item("ticket_5", StoreShelf.Tickets, 400, 5), Item("ticket_12", StoreShelf.Tickets, 850, 12)
        };

        private static StoreItem Item(string id, StoreShelf shelf, int price, int amount = 1) => new StoreItem { Id = id, Shelf = shelf, Price = price, Amount = amount };

        public static StoreItem Find(string id) => Array.Find(Store, i => i.Id == id);
        /// <summary>The vehicle of this name, or the free one.</summary>
        public static string Vehicle(string id) => Find(id) != null && Find(id).Shelf == StoreShelf.Vehicles ? id : "bicycle";

        public static string Theme(string id) => Find(id) != null && Find(id).Shelf == StoreShelf.Themes ? id : CommonTheme;

        /// <summary>A vehicle for a computer player that nobody at the table has yet.</summary>
        public static string ComputerVehicle(List<SeatPlan> seats) =>
            Array.Find(new[] { "scooter", "tuktuk", "car", "bicycle" }, v => !seats.Exists(s => s.Vehicle == v)) ?? "bicycle";

        public int Coins { get; private set; } = FirstCoins;
        public int Tickets { get; private set; } = FirstTickets;
        public string Ride { get; private set; } = "bicycle";
        public string Look { get; private set; } = CommonTheme;
        /// <summary>The cards chosen to go into the next match, at most PowerCards.MayBring.</summary>
        public string Packed { get; private set; } = "";
        private string cards = "sg";                               // one letter for each card owned
        private readonly List<string> owned = new List<string>();  // paid vehicles and themes
        private int giftDay, entered, rewarded;

        public int CountOf(string card) => cards.Count(c => c.ToString() == card);
        public bool Owns(string id) => Find(id) != null && (Find(id).Price == 0 || owned.Contains(id));

        /// <summary>Pay for something in the store. False when the coins are not enough or it is owned already.</summary>
        public bool Buy(string id)
        {
            var item = Find(id);
            if (item == null || Coins < item.Price || Owns(id)) return false;
            Coins -= item.Price;
            if (item.Shelf == StoreShelf.Cards) cards += item.Id;
            else if (item.Shelf == StoreShelf.Tickets) Tickets += item.Amount;
            else { owned.Add(id); Use(id); }
            return true;
        }

        /// <summary>Choose an owned vehicle or theme.</summary>
        public void Use(string id)
        {
            if (!Owns(id)) return;
            if (Find(id).Shelf == StoreShelf.Vehicles) Ride = id;
            if (Find(id).Shelf == StoreShelf.Themes) Look = id;
        }

        /// <summary>Put a card into the next match, or take it out again.</summary>
        public void Pack(string card)
        {
            int at = Packed.IndexOf(card, StringComparison.Ordinal);
            if (at >= 0) Packed = Packed.Remove(at, 1);
            else if (CountOf(card) > 0 && Packed.Length < PowerCards.MayBring) Packed += card;
        }

        // ---- gifts and matches ------------------------------------------------------

        public bool GiftReady(int day) => day > giftDay;

        /// <summary>Once a day. Days are counted from any fixed date.</summary>
        public bool TakeGift(int day)
        {
            if (!GiftReady(day)) return false;
            giftDay = day;
            Coins += DailyCoins;
            Tickets += DailyTickets;
            return true;
        }

        /// <summary>
        /// Pay for a match when it opens: the cards brought into it, and a ticket if it
        /// is online. The number of the match is remembered, so coming back is free.
        /// </summary>
        public void Enter(int match, string brought, bool online)
        {
            if (match == entered) return;
            entered = match;
            foreach (char c in brought) Remove(c);
            if (online && Tickets > 0) Tickets--;
        }

        private void Remove(char c)
        {
            int at = cards.IndexOf(c);
            if (at >= 0) cards = cards.Remove(at, 1);
            // what is packed must still be there
            foreach (char p in PowerCards.All)
                while (Packed.Count(x => x == p) > CountOf(p.ToString())) Packed = Packed.Remove(Packed.IndexOf(p), 1);
        }

        public static int Reward(int minutes, bool won, bool bankrupt) => 
            bankrupt ? 30 : won ? minutes * 8 : minutes * 3;

        /// <summary>The end of a match: coins, and brought cards that were not played come back. Returns the coins, 0 if already given.</summary>
        public int Finish(int match, int minutes, bool won, bool bankrupt, string brought, string hand)
        {
            if (match != entered || match == rewarded) return 0;
            rewarded = match;
            int coins = Reward(minutes, won, bankrupt);
            Coins += coins;
            foreach (char c in brought)
            {
                int at = hand.IndexOf(c);
                if (at < 0) continue;
                hand = hand.Remove(at, 1);
                cards += c;
            }
            return coins;
        }

        // ---- on the phone --------------------------------------------------------------

        public string Encode() => string.Join("|", new[] { "1", N(Coins), N(Tickets), cards, string.Join(",", owned.ToArray()), Ride, Look, Packed, N(giftDay), N(entered), N(rewarded) });

        private static string N(int v) => v.ToString(CultureInfo.InvariantCulture);
        private static int N(string s) { int v; return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : 0; }

        /// <summary>A new account when there is nothing saved or it cannot be read.</summary>
        public static Account Decode(string text)
        {
            var a = new Account();
            var f = (text ?? "").Split('|');
            if (f.Length != 11 || f[0] != "1") return a;
            a.Coins = Math.Max(0, N(f[1]));
            a.Tickets = Math.Max(0, N(f[2]));
            a.cards = new string(f[3].Where(c => PowerCards.All.IndexOf(c) >= 0).ToArray());
            foreach (string id in f[4].Split(',')) if (Find(id) != null) a.owned.Add(id);
            a.Use(f[5]);
            a.Use(f[6]);
            foreach (char c in f[7]) if (a.Packed.Count(x => x == c) < a.CountOf(c.ToString()) && a.Packed.Length < PowerCards.MayBring) a.Packed += c;
            a.giftDay = N(f[8]);
            a.entered = N(f[9]);
            a.rewarded = N(f[10]);
            return a;
        }
    }
}
