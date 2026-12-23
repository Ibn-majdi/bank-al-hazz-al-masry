using System.Collections.Generic;
using UnityEngine;

namespace BankAlHazz
{
    /// <summary>What a drawn card does.</summary>
    public enum CardEffect
    {
        Collect,         // from the Bank
        CollectFromEach, // from every other player
        AdvanceToGo,     // and take the salary
        Pay,             // to the Bank
        PayEach,         // to every other player
        Repairs,         // Amount for each house, PerHotel for each hotel
        GoToJail
    }

    public class EventCard
    {
        public readonly string TextAr, TextEn;
        public readonly CardEffect Effect;
        public readonly int Amount, PerHotel;

        public EventCard(string ar, string en, CardEffect effect, int amount = 0, int perHotel = 0)
        {
            TextAr = ar; TextEn = en; Effect = effect; Amount = amount; PerHotel = perHotel;
        }
    }

    /// <summary>A shuffled pile. The drawn card goes back under it.</summary>
    public abstract class CardDeck : MonoBehaviour
    {
        private readonly List<EventCard> pile = new List<EventCard>();

        public abstract IReadOnlyList<EventCard> Cards { get; }

        /// <summary>The whole deck in the order this seed gives, the same on every phone.</summary>
        public void Reset(int seed)
        {
            var rng = new System.Random(seed);
            pile.Clear();
            pile.AddRange(Cards);
            for (int i = pile.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                var other = pile[i]; pile[i] = pile[j]; pile[j] = other;
            }
        }

        public EventCard Draw()
        {
            if (pile.Count == 0) Reset(new System.Random().Next());
            var card = pile[0];
            pile.RemoveAt(0);
            pile.Add(card);
            return card;
        }
    }
}
