using System.Collections.Generic;
using UnityEngine;

namespace BankAlHazz
{
    public enum AIDifficulty { Easy, Normal, Hard }

    /// <summary>
    /// AI opponent. Acts in 2–5 seconds, never stalls the clock.
    /// Easy: buys cautiously, misses set value. Normal: buys/builds/trades
    /// and keeps a cash reserve. Hard: blocks opponent sets, leaves auctions
    /// early, trades aggressively for monopolies.
    /// The AI must buy, build, trade and bid — not just roll.
    /// </summary>
    public class AIManager : MonoBehaviour
    {
        public AIDifficulty Difficulty = AIDifficulty.Normal;

        private GameManager gameManager;
        private Board board;
        private Bank bank;
        private System.Random rng = new System.Random();

        public void Initialize(GameManager manager, Board boardToUse, Bank bankToUse)
        {
            gameManager = manager;
            board = boardToUse;
            bank = bankToUse;
        }

        /// <summary>Decide whether to buy the property the AI just landed on.</summary>
        public bool ShouldBuy(Player ai, Property property)
        {
            int price = gameManager.PriceFor(ai, property);
            if (!ai.CanAfford(price)) return false;
            int reserve = Difficulty == AIDifficulty.Easy ? 400
                : Difficulty == AIDifficulty.Normal ? 200 : 100;
            if (ai.Cash - price < reserve && Difficulty != AIDifficulty.Hard)
            {
                // Easy/Normal keep a cash reserve; Hard will go nearly broke for a set.
                if (!CompletesSet(ai, property)) return false;
            }
            if (Difficulty == AIDifficulty.Easy) return rng.NextDouble() < 0.7;
            return true;
        }

        /// <summary>The helper card to play now, as a choice of the match, or null.</summary>
        public string CardToPlay(Player ai)
        {
            if (gameManager.CanPlayCard(PowerCards.JailKey)) return Play(PowerCards.JailKey);
            if (rng.Next(3) == 0) return null; // not always, so it stays a surprise
            for (int steps = 1; steps <= 6; steps++)
            {
                if (!gameManager.CanPlayCard(PowerCards.Steps, steps)) break;
                var city = board.GetSquare((ai.Position + steps) % board.Size).Property;
                if (city != null && !city.IsOwned && CompletesSet(ai, city) && ai.CanAfford(city.Price)) return Play(PowerCards.Steps) + steps;
            }
            int free = 0, others = 0;
            foreach (var sq in board.Squares)
            {
                if (sq.Property == null) continue;
                if (sq.Property.Owner == null) free++; else if (sq.Property.Owner != ai) others++;
            }
            if (free > 3 && ai.Cash > 350 && gameManager.CanPlayCard(PowerCards.RollAgain)) return Play(PowerCards.RollAgain);
            if (gameManager.CanRoll && free > 8 && ai.Cash > 250 && gameManager.CanPlayCard(PowerCards.HalfPrice)) return Play(PowerCards.HalfPrice);
            if (gameManager.CanRoll && others > 5 && gameManager.CanPlayCard(PowerCards.Shield)) return Play(PowerCards.Shield);
            if (ai.Properties.Count > 4 && gameManager.CanPlayCard(PowerCards.DoubleRent)) return Play(PowerCards.DoubleRent);
            return null;
        }

        private static string Play(char card) => MatchAction.Card + card;

        /// <summary>Would buying this property complete a colour set?</summary>
        public bool CompletesSet(Player ai, Property property)
        {
            if (!property.IsStreet) return false;
            foreach (var p in board.PropertiesInGroup(property.Group))
                if (p != property && p.Owner != ai) return false;
            return true;
        }

        /// <summary>Maximum the AI will bid in an auction.</summary>
        public int MaxAuctionBid(Player ai, Property property)
        {
            int baseValue = property.Price;
            if (CompletesSet(ai, property)) baseValue = (int)(property.Price * 1.5f);
            switch (Difficulty)
            {
                case AIDifficulty.Easy: return (int)(baseValue * 0.8f);
                case AIDifficulty.Hard: return (int)(baseValue * 1.3f);
                default: return baseValue;
            }
        }

        /// <summary>Build houses where it is most profitable, respecting even building.</summary>
        public void BuildPhase(Player ai)
        {
            foreach (var group in System.Enum.GetValues(typeof(PropertyGroup)))
            {
                var g = (PropertyGroup)group;
                if (!ai.OwnsFullSet(board, g)) continue;
                foreach (var p in board.PropertiesInGroup(g))
                {
                    // Keep enough cash to survive the next rent.
                    if (ai.Cash - p.HouseCost < 200) continue;
                    if (bank.BuildHotel(ai, p, gameManager.HousesForHotel)) continue;
                    bank.BuildHouse(ai, p);
                }
            }
        }

        /// <summary>
        /// Evaluate a trade offer from the AI's side. Hard AI blocks opponent
        /// sets: it refuses to give away the last property of a set the
        /// opponent would complete, and overpays to complete its own.
        /// </summary>
        public bool EvaluateTrade(Player ai, TradeOffer give, TradeOffer receive)
        {
            // Value what the AI would receive.
            int receiveValue = receive.Cash;
            foreach (var p in receive.Properties)
            {
                receiveValue += p.IsMortgaged ? p.Price / 2 : p.Price;
                if (CompletesSet(ai, p)) receiveValue += p.Price / 2; // set bonus
            }
            // Value what the AI would give away.
            int giveValue = give.Cash;
            foreach (var p in give.Properties)
            {
                giveValue += p.IsMortgaged ? p.Price / 2 : p.Price;
                // Never hand the opponent their completing property cheaply.
                if (WouldCompleteSetFor(give.From, p)) giveValue += p.Price;
            }

            int threshold = Difficulty == AIDifficulty.Easy ? 0
                : Difficulty == AIDifficulty.Normal ? -50 : -100;
            return receiveValue - giveValue > threshold;
        }

        private bool WouldCompleteSetFor(Player player, Property property)
        {
            if (!property.IsStreet) return false;
            foreach (var p in board.PropertiesInGroup(property.Group))
                if (p != property && p.Owner != player) return false;
            return true;
        }

        /// <summary>Delay before the AI acts, so its turn reads as thinking, not instant.</summary>
        public float ThinkDelaySeconds()
        {
            return Difficulty == AIDifficulty.Easy ? 2f : 3f;
        }
    }
}
