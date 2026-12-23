using System;
using UnityEngine;

namespace BankAlHazz.UI
{
    /// <summary>The account on this phone, and saving it after every change.</summary>
    public static class Profile
    {
        private const string Key = "account";
        private static Account account;

        public static Account Mine => account ?? (account = Account.Decode(PlayerPrefs.GetString(Key, "")));

        public static void Save()
        {
            PlayerPrefs.SetString(Key, Mine.Encode());
            PlayerPrefs.Save();
        }

        public static int Today => (int)(DateTime.Now.Date - new DateTime(2026, 1, 1)).TotalDays + 1;

        /// <summary>The seat this player takes in a match.</summary>
        public static SeatPlan Seat(string name, string avatar) => new SeatPlan { Name = name, Avatar = avatar, Vehicle = Mine.Ride, Cards = Mine.Packed, Theme = Mine.Look };

        public static void Enter(IMatchLink link)
        {
            Mine.Enter(link.Plan.Seed, link.Plan.Seats[link.MySeat].Cards, link.Online);
            Save();
        }

        /// <summary>The coins for a finished match, once.</summary>
        public static int Finish(IMatchLink link, Player me, bool won)
        {
            int coins = Mine.Finish(link.Plan.Seed, link.Plan.Minutes, won, me.IsBankrupt, link.Plan.Seats[link.MySeat].Cards, me.Cards);
            Save();
            return coins;
        }
    }
}
