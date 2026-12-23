namespace BankAlHazz
{
    public enum GameEventKind { Dice, Move, Money, Card, Jailed, StayInJail, LeftJail, Bankrupt, Power }

    /// <summary>
    /// One thing that happened in the match, in order. The rules resolve a roll
    /// instantly; the UI replays these events with animation. An online host can
    /// send the same list to the other phones.
    /// </summary>
    public class GameEvent
    {
        public GameEventKind Kind;
        public Player Player;      // who it happened to (for Money: who pays, null = Bank)
        public Player Other;       // for Money: who receives, null = Bank
        public int Amount;
        public int From, To;       // Move: board squares
        public bool Backwards;     // Move
        public int Die1, Die2;     // Dice
        public bool IsChance;      // Card: Chance (true) or Community Chest (false)
        public char Power;         // Power: a helper card that just worked (Amount: the rent it changed)
        public string TextAr, TextEn;
    }
}
