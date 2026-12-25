using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace BankAlHazz.Server
{
    /// <summary>One match as the server keeps it, where no phone can write.</summary>
    public class Sitting
    {
        public int Match;          // its number in the room
        public string Host;        // the member the room is written as
        public string Plan, Log = "";
        public long Started, Last; // milliseconds
        public int Batch;          // decisions made at Last: the phones need time to show them
        public string Away = "";   // seats the computer plays for
        public bool Over;
        public string Lock;        // changes with every save
    }

    /// <summary>What the server needs from the outside. Tests replace it.</summary>
    public interface ITableStore
    {
        long Now { get; }
        /// <summary>Null when this room never had a match.</summary>
        Task<Sitting> Load(string room);
        /// <summary>False when somebody else saved in between.</summary>
        Task<bool> Save(string room, Sitting sitting);
        /// <summary>The room, or null when it does not exist.</summary>
        Task<LobbyState> Room(string room);
        Task Show(string room, string host, Dictionary<string, string> data);
    }

    /// <summary>
    /// The table on the server. It alone rolls the dice, keeps the clock, plays for
    /// computers and missing players, and judges what everybody asks for. Phones
    /// send a wish and play the list of decisions they get back.
    /// </summary>
    public class Table
    {
        // The phones show dice, driving and paying before the next player can choose.
        public const int Patience = 15, PerDecision = 9;
        /// <summary>Most decisions of one call: more would arrive faster than phones can show them.</summary>
        public const int MostAtOnce = 6;
        private const int Tries = 4;

        private readonly ITableStore store;
        public Table(ITableStore s) { store = s; }

        /// <summary>The owner of the room starts a match. The plan is made here, not on a phone.</summary>
        public async Task<TableReply> Open(string room, string caller)
        {
            var lobby = await store.Room(room);
            if (lobby == null || lobby.Member(caller) == null) return new TableReply { Error = "closed" };
            if (lobby.HostId != caller) return new TableReply { Error = "not_host" };
            if (lobby["v"] != RoomSession.Protocol) return new TableReply { Error = "version" };
            var old = await store.Load(room);
            if (old != null && !old.Over && old.Match == lobby.Number("m", 0) && lobby["plan"] == old.Plan)
            {
                int count; // asked twice: the first reply got lost
                return Answer(old, Replay(MatchPlan.Decode(old.Plan), old.Log, out count), 0);
            }
            var plan = MatchPlan.Decode(RoomSession.PlanFor(lobby, Wardrobe.Characters).Encode()); // unusable settings come out null
            if (plan == null || plan.Seats.Count < GameConfig.MinPlayingSeats) return new TableReply { Error = "too_few" };
            long now = store.Now;
            var s = new Sitting { Match = Math.Max(old == null ? 0 : old.Match, lobby.Number("m", 0)) + 1, Host = caller, Plan = plan.Encode(), Started = now, Last = now, Lock = old == null ? null : old.Lock };
            var referee = new Referee(plan);
            GoOn(s, plan, referee, 0);
            if (!await store.Save(room, s)) return new TableReply { Error = "busy" };
            var show = new Dictionary<string, string> { { "plan", s.Plan }, { "m", s.Match.ToString() } };
            var pages = Pages(s.Log);
            for (int i = 0; i < RoomSession.MaxPages; i++)
                if (i < pages.Count) show["l" + i] = pages[i]; else if (lobby["l" + i] != "") show["l" + i] = "";
            await store.Show(room, s.Host, show);
            return Answer(s, referee, 0);
        }

        /// <summary>
        /// A player wants to decide number step of a match. An empty choice asks for
        /// nothing: it brings news, says the player is back, and lets the match go on
        /// when the one it waits for is late.
        /// </summary>
        public async Task<TableReply> Play(string room, string caller, int match, int step, string choice)
        {
            for (int attempt = 0; attempt < Tries; attempt++)
            {
                var s = await store.Load(room);
                if (s == null || s.Match != match) return new TableReply { Error = "closed" };
                var plan = MatchPlan.Decode(s.Plan);
                int seat = plan.SeatOf(caller);
                if (seat < 0) return new TableReply { Error = "closed" };
                int count;
                var referee = Replay(plan, s.Log, out count);
                step = Math.Max(0, Math.Min(step, count));
                if (s.Over) return Answer(s, referee, step);

                string away = s.Away, error = null;
                s.Away = away.Replace(seat.ToString(), "");
                var ask = referee.Now;
                int next = ask.Player.SeatIndex;
                bool computer = ask.Player.IsAI || s.Away.Contains(next.ToString());
                if (string.IsNullOrEmpty(choice))
                {
                    if (step != count) error = "early"; // others were here already, and this phone has not seen it
                    else if (!computer)
                    {
                        if (Wait(s, ask) > 0 && !await Left(room, plan.Seats[next].Id)) error = "early";
                        else
                        {
                            Add(s, referee, ask.Otherwise);
                            if (next != seat) s.Away += next; // the computer plays on for them
                            GoOn(s, plan, referee, 1);
                        }
                    }
                    else GoOn(s, plan, referee, 0);
                }
                else if (step != count) error = "early";       // the phone has not seen everything yet
                else if (next != seat) error = "not_yours";
                else if (!ask.Allows(choice)) error = "not_allowed";
                else { Add(s, referee, choice); GoOn(s, plan, referee, 1); }

                if (error == null || s.Away != away)
                {
                    if (!await store.Save(room, s)) continue; // somebody was faster: look again
                }
                if (error == null)
                {
                    // the page before the last too, in case the last call could not show it
                    var pages = Pages(s.Log);
                    var show = new Dictionary<string, string>();
                    for (int i = Math.Max(0, pages.Count - 2); i < pages.Count; i++) show["l" + i] = pages[i];
                    if (show.Count > 0) await store.Show(room, s.Host, show);
                }
                var reply = Answer(s, referee, step);
                reply.Error = error;
                return reply;
            }
            return new TableReply { Error = "busy" };
        }

        private async Task<bool> Left(string room, string player)
        {
            var lobby = await store.Room(room);
            return lobby != null && lobby.Member(player) == null;
        }

        // ---- the list of decisions ---------------------------------------------------------

        private static Referee Replay(MatchPlan plan, string log, out int count)
        {
            var referee = new Referee(plan);
            count = 0;
            foreach (string part in log.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                // only a new version of the rules can bring this about
                if (!referee.Take(MatchAction.Decode(part))) throw new InvalidOperationException("The match does not follow the rules at " + count);
                count++;
            }
            return referee;
        }

        /// <summary>The computers' decisions up to the next person, or as many as the phones can show.</summary>
        private void GoOn(Sitting s, MatchPlan plan, Referee referee, int made)
        {
            int n = made;
            while (referee.Now != null && n < MostAtOnce && (referee.Now.Player.IsAI || s.Away.Contains(referee.Now.Player.SeatIndex.ToString())))
            {
                Add(s, referee, referee.Now.Computer());
                n++;
            }
            s.Last = store.Now;
            s.Batch = n;
            s.Over = referee.Now == null;
        }

        private void Add(Sitting s, Referee referee, string choice)
        {
            int left = Math.Max(0, referee.Game.MatchLengthMinutes * 60 - (int)((store.Now - s.Started) / 1000));
            bool full = Pages(s.Log).Count >= RoomSession.MaxPages - 1;
            var action = referee.Sign(choice, left, left == 0 || full);
            if (!referee.Take(action)) throw new InvalidOperationException("The rules refused " + choice);
            s.Log += action.Encode() + ";";
        }

        /// <summary>Entries stay whole, and a page that is full never changes again.</summary>
        public static List<string> Pages(string log)
        {
            var pages = new List<string>();
            foreach (string part in log.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string entry = part + ";";
                if (pages.Count == 0 || pages[pages.Count - 1].Length + entry.Length > RoomSession.PageLength && pages.Count < RoomSession.MaxPages) pages.Add("");
                pages[pages.Count - 1] += entry;
            }
            return pages;
        }

        private int Wait(Sitting s, Ask ask) =>
            Math.Max(0, (int)((s.Last - store.Now) / 1000) + ask.Seconds + Patience + PerDecision * s.Batch);

        private TableReply Answer(Sitting s, Referee referee, int from)
        {
            var entries = s.Log.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            var ask = referee.Now;
            return new TableReply
            {
                Match = s.Match, From = from, Count = entries.Length, Log = string.Concat(entries.Skip(from).Select(e => e + ";")),
                Seat = ask == null ? -1 : ask.Player.SeatIndex, Otherwise = ask == null ? null : ask.Otherwise,
                Wait = ask == null || ask.Player.IsAI || s.Away.Contains(ask.Player.SeatIndex.ToString()) ? 0 : Wait(s, ask), Over = s.Over,
                Cash = Decoded(s).Select((x, i) => CashOf(referee, i)).ToArray()
            };
        }

        private static List<SeatPlan> Decoded(Sitting s) => MatchPlan.Decode(s.Plan).Seats;

        private static int CashOf(Referee referee, int seat)
        {
            var p = referee.Game.Players.Find(q => q.SeatIndex == seat);
            return p == null ? 0 : p.Cash; // the bankrupt are gone
        }
    }
}
