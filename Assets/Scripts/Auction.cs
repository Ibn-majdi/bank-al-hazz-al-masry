using System.Collections.Generic;
using UnityEngine;

namespace BankAlHazz
{
    /// <summary>
    /// A player puts a property of their own up for auction (owner's rule, 24 Dec
    /// 2026: the Bank never auctions; landing on a free city is buy or skip).
    /// The seller names the opening price and does not bid; the highest bid goes
    /// to the seller. Without a bid the property stays where it is.
    /// </summary>
    public class Auction : MonoBehaviour
    {
        public Property Property { get; private set; }
        public Player Seller { get; private set; }
        public bool IsRunning { get; private set; }
        /// <summary>The highest bid, or the opening price while nobody has bid.</summary>
        public int CurrentBid { get; private set; }
        public Player CurrentBidder { get; private set; }

        private readonly List<Player> activeBidders = new List<Player>();

        public bool IsBidding(Player player) => activeBidders.Contains(player);

        public void StartAuction(Property property, Player seller, List<Player> players, int opening)
        {
            Property = property;
            Seller = seller;
            IsRunning = true;
            CurrentBid = opening;
            CurrentBidder = null;
            activeBidders.Clear();
            foreach (var p in players) if (p != seller) activeBidders.Add(p);
        }

        /// <summary>Place a bid. Must exceed the current bid by at least the minimum increment.</summary>
        public bool PlaceBid(Player player, int amount)
        {
            if (!IsRunning || !activeBidders.Contains(player)) return false;
            if (amount < CurrentBid + GameConfig.AuctionMinIncrement) return false;
            if (!player.CanAfford(amount)) return false;
            CurrentBid = amount;
            CurrentBidder = player;
            // Everyone else is already out: the bid wins.
            if (activeBidders.Count == 1) Finish();
            return true;
        }

        public void Pass(Player player)
        {
            if (!IsRunning) return;
            activeBidders.Remove(player);
            // Last bidder standing wins; if everybody passed, there is no sale.
            if (activeBidders.Count == 0 || (activeBidders.Count == 1 && CurrentBidder == activeBidders[0])) Finish();
        }

        private void Finish()
        {
            IsRunning = false;
            if (CurrentBidder == null) return;
            CurrentBidder.Pay(CurrentBid);
            Seller.Receive(CurrentBid);
            Seller.Properties.Remove(Property);
            CurrentBidder.Properties.Add(Property);
            Property.Owner = CurrentBidder;
        }
    }
}
