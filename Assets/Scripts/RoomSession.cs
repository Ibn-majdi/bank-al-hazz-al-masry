using System;
using System.Collections.Generic;
using System.Text;

namespace BankAlHazz
{
    /// <summary>One phone in a room. Data is written by that phone only.</summary>
    public class LobbyMember
    {
        public string Id;
        public Dictionary<string, string> Data = new Dictionary<string, string>();
        public string this[string key] { get { string v; return Data.TryGetValue(key, out v) ? v : ""; } }
    }

    /// <summary>A room as the service last described it. Data is written by the host only.</summary>
    public class LobbyState
    {
        public string Id, Code, HostId;
        public int Version;
        public Dictionary<string, string> Data = new Dictionary<string, string>();
        public List<LobbyMember> Members = new List<LobbyMember>();
        public string this[string key] { get { string v; return Data.TryGetValue(key, out v) ? v : ""; } }
        public int Number(string key, int otherwise) { int v; return int.TryParse(this[key], out v) ? v : otherwise; }
        public LobbyMember Member(string id) => Members.Find(m => m.Id == id);
    }

    public class LobbyReply
    {
        /// <summary>Null when it worked, otherwise a text key: e_network, e_not_found, e_full, e_already, e_busy, e_other.</summary>
        public string Error;
        /// <summary>Null after an error, and when nothing changed since the version asked about.</summary>
        public LobbyState Lobby;
    }

    /// <summary>What the table on the server (Server/Table.cs) answers.</summary>
    public class TableReply
    {
        /// <summary>
        /// Null when it worked. From the table: closed, not_host, version, too_few, not_yours,
        /// not_allowed, early, busy. Not reached at all: e_network, e_busy.
        /// </summary>
        public string Error { get; set; }
        public int Match { get; set; }
        /// <summary>The entries of Log start at From; Count is how many there are in all.</summary>
        public int From { get; set; }
        public int Count { get; set; }
        public string Log { get; set; } = "";
        /// <summary>Whose decision is next, what happens without one, and in how many seconds anybody may ask for that.</summary>
        public int Seat { get; set; } = -1;
        public string Otherwise { get; set; }
        public int Wait { get; set; }
        public bool Over { get; set; }
        public int[] Cash { get; set; }

        /// <summary>From the reply of Unity Cloud Code.</summary>
        public static TableReply Read(long status, object json)
        {
            var o = MiniJson.At(json, "output");
            if (status != 200 || !(o is Dictionary<string, object>)) return new TableReply { Error = status == 429 ? "e_busy" : "e_network" };
            Func<string, int> number = key => MiniJson.At(o, key) is double d ? (int)d : 0;
            return new TableReply
            {
                Error = MiniJson.At(o, "error") as string, Match = number("match"), From = number("from"), Count = number("count"),
                Log = MiniJson.At(o, "log") as string ?? "", Seat = number("seat"), Wait = number("wait"),
                Otherwise = MiniJson.At(o, "otherwise") as string, Over = MiniJson.At(o, "over") is bool b && b
            };
        }
    }

    /// <summary>
    /// What the game needs from online services: a shared notice board per room,
    /// and the table that decides. Replies must arrive on Unity's main thread.
    /// </summary>
    public interface ILobbyService
    {
        string MyId { get; }
        void Create(int maxPlayers, Dictionary<string, string> data, Dictionary<string, string> mine, Action<LobbyReply> done);
        void Join(string code, Dictionary<string, string> mine, Action<LobbyReply> done);
        /// <summary>The room, unless it is still at the version this phone knows (0 = knows nothing).</summary>
        void Get(string lobbyId, int known, Action<LobbyReply> done);
        void Update(string lobbyId, Dictionary<string, string> data, Action<LobbyReply> done);
        void UpdateMe(string lobbyId, Dictionary<string, string> mine, Action<LobbyReply> done);
        void KeepAlive(string lobbyId);
        void Leave(string lobbyId);
        /// <summary>The host asks the server to start a match with everybody in the room.</summary>
        void OpenTable(string lobbyId, Action<TableReply> done);
        /// <summary>Make decision number step of a match. An empty choice asks for news and lets the match go on.</summary>
        void PlayTable(string lobbyId, int match, int step, string choice, Action<TableReply> done);
    }

    /// <summary>
    /// A room and the matches played in it, on one phone. The server decides: a
    /// phone sends it wishes and plays the list of decisions that the server
    /// writes to the room. The same list lets a phone that lost its connection
    /// catch up.
    /// </summary>
    public class RoomSession : IMatchLink
    {
        public const string Protocol = "6";
        public const int PageLength = 1800, MaxPages = 13; // the list of decisions in the room's data: l0, l1, ...
        private const float PollEvery = 1.2f, AliveEvery = 12, KeepEvery = 12, AwayAfter = 38, HostGoneAfter = 32;
        private const float WriteEvery = 1.05f; // the service allows 60 a minute of each kind: the room, and my own entry

        private readonly ILobbyService service;
        private LobbyState lobby;
        private float clock, nextPoll, nextLobbyWrite, nextMyWrite, nextAlive, nextKeep;
        private bool polling, writing, left, calling;
        private int alive, failures;
        private Dictionary<string, string> forLobby = new Dictionary<string, string>(), forMe = new Dictionary<string, string>();

        private class Sign { public string Beat, Said; public float At; }
        private readonly Dictionary<string, Sign> signs = new Dictionary<string, Sign>();

        // the match on this phone
        private int match;                // number of the match being played, 0 = none
        private int finished;             // number of the last match that ended here
        private readonly List<MatchAction> log = new List<MatchAction>();
        private readonly List<string> entries = new List<string>(); // the same as written
        private string wish;              // what this phone's player wants, until the server has it
        private int wishAt;
        private int waitingFor = -1;      // the seat whose decision the screen waits for
        private int fakeAt = -1;          // an entry of the room that the server knows nothing of
        private string fake;
        private float nextCall, nextNudge, nextCheck;
        private bool starting, check, soon;

        private RoomSession(ILobbyService s, LobbyState state) { service = s; Adopt(state); }

        // ---- getting in ---------------------------------------------------------

        public static void Create(ILobbyService s, SeatPlan me, Action<RoomSession, string> done)
        {
            var data = new Dictionary<string, string> { { "v", Protocol }, { "size", "40" }, { "minutes", "60" }, { "ai", "0" }, { "m", "0" }, { "plan", "" } };
            s.Create(GameConfig.MaxPlayingSeats, data, Card(me), Entered(s, done));
        }

        public static void Join(ILobbyService s, string code, SeatPlan me, Action<RoomSession, string> done) =>
            s.Join(CleanCode(code), Card(me), Entered(s, done));

        /// <summary>Back into a room this phone was in before the app closed.</summary>
        public static void Return(ILobbyService s, string lobbyId, Action<RoomSession, string> done) => s.Get(lobbyId, 0, Entered(s, done));

        private static Action<LobbyReply> Entered(ILobbyService s, Action<RoomSession, string> done) => reply =>
        {
            if (reply.Error != null) { done(null, reply.Error); return; }
            var l = reply.Lobby;
            if (l.Member(s.MyId) == null) { done(null, "e_closed"); return; }
            string problem = l["v"] != Protocol ? "e_other" : null;
            // a match is running and it was not started with this phone
            var plan = MatchPlan.Decode(l["plan"]);
            if (problem == null && plan != null && plan.SeatOf(s.MyId) < 0) problem = "e_started";
            if (problem != null) { s.Leave(l.Id); done(null, problem); return; }
            done(new RoomSession(s, l), null);
        };

        private static Dictionary<string, string> Card(SeatPlan me) =>
            new Dictionary<string, string> { { "name", PlayerName.Clean(me.Name) }, { "avatar", me.Avatar }, { "ride", me.Vehicle }, { "cards", me.Cards }, { "theme", me.Theme }, { "look", me.Outfit }, { "say", "" }, { "t", "0" } };

        public static string CleanCode(string raw)
        {
            var b = new StringBuilder();
            foreach (char c in (raw ?? "").ToUpperInvariant())
                if ((c >= 'A' && c <= 'Z' || c >= '0' && c <= '9') && b.Length < 8) b.Append(c);
            return b.ToString();
        }

        // ---- the room ---------------------------------------------------------------

        public string LobbyId => lobby.Id;
        public string Code => lobby.Code;
        public List<LobbyMember> Members => lobby.Members;
        public string MyId => service.MyId;
        public bool IsHostId(string id) => lobby.HostId == id;
        public int BoardSize => Number("size", 40);
        public int Minutes => Number("minutes", 60);
        public int Computers => ComputersIn(lobby);
        public bool Starting => starting;
        public bool CanStart => IsHost && !starting && lobby.Members.Count + Computers >= GameConfig.MinPlayingSeats;
        /// <summary>The room no longer exists, or this phone is no longer in it.</summary>
        public bool Closed { get; private set; }
        /// <summary>A match has been started that this phone has not opened yet.</summary>
        public bool MatchWaiting => match == 0 && Number("m", 0) > finished && MatchPlan.Decode(lobby["plan"]) is MatchPlan p && p.SeatOf(MyId) >= 0;

        private int Number(string key, int otherwise) => lobby.Number(key, otherwise);

        public void Set(string key, int value) { if (IsHost) Write(key, value.ToString()); }

        /// <summary>Tell the room which vehicle and cards this phone will play with next.</summary>
        public void ShowMe(SeatPlan me) { forMe["ride"] = me.Vehicle; forMe["cards"] = me.Cards; forMe["theme"] = me.Theme; }

        private void Write(string key, string value)
        {
            lobby.Data[key] = value; // shown at once, sent with the next write
            forLobby[key] = value;
        }

        /// <summary>The server starts it, once the last changes to the room have arrived there.</summary>
        public void StartMatch() { if (CanStart) { starting = true; startProblem = null; } }

        private string startProblem;

        private void Open()
        {
            calling = true;
            service.OpenTable(lobby.Id, reply =>
            {
                calling = false;
                nextPoll = clock;
                if (reply.Error == "e_network" || reply.Error == "e_busy" || reply.Error == "busy")
                {
                    failures++; // asking again is safe: the server starts it only once
                    nextCall = clock + Backoff;
                    return;
                }
                starting = false;
                startProblem = reply.Error == null ? null : "e_other";
            });
        }

        /// <summary>The next match of a room as its settings are now.</summary>
        public static MatchPlan PlanFor(LobbyState lobby, string[] avatars)
        {
            var plan = new MatchPlan { BoardSize = lobby.Number("size", 40), Minutes = lobby.Number("minutes", 60), Seed = MatchAction.NewSeed() };
            foreach (var m in lobby.Members)
                plan.Seats.Add(new SeatPlan { Id = m.Id, Name = m["name"], Avatar = Array.IndexOf(avatars, m["avatar"]) >= 0 ? m["avatar"] : avatars[0], Vehicle = Account.Vehicle(m["ride"]), Cards = PowerCards.Clean(m["cards"]), Theme = Account.Theme(m["theme"]), Outfit = Wardrobe.Clean(m["look"]) });
            for (int i = ComputersIn(lobby); i > 0; i--)
                plan.Seats.Add(new SeatPlan { IsAI = true, Avatar = Array.Find(avatars, a => !plan.Seats.Exists(s => s.Avatar == a)) ?? avatars[0], Vehicle = Account.ComputerVehicle(plan.Seats) });
            return plan;
        }

        private static int ComputersIn(LobbyState lobby) => Math.Max(0, Math.Min(lobby.Number("ai", 0), GameConfig.MaxPlayingSeats - lobby.Members.Count));

        public void OpenMatch()
        {
            Plan = MatchPlan.Decode(lobby["plan"]);
            match = Number("m", 0);
            MySeat = Plan.SeatOf(MyId);
            heard.Clear();
            log.Clear();
            entries.Clear();
            wish = null;
            waitingFor = fakeAt = -1;
            ReadLog();
            Rewind();
            check = true; // also tells the server that this player is here
            nextCheck = nextCall = 0;
        }

        /// <summary>The match ended here: back to the room for another one.</summary>
        public void CloseMatch()
        {
            finished = match;
            match = 0;
            if (IsHost) Write("plan", ""); // new players may join again
        }

        // ---- the clockwork ---------------------------------------------------------------

        public void Tick(float dt)
        {
            if (left || Closed) return;
            clock += dt;
            if (clock >= nextAlive)
            {
                nextAlive = clock + AliveEvery;
                forMe["t"] = (++alive).ToString();
            }
            if (IsHost && clock >= nextKeep) { nextKeep = clock + KeepEvery; service.KeepAlive(lobby.Id); }
            if (starting && MatchWaiting) starting = false; // only the reply got lost
            if (!calling && clock >= nextCall)
            {
                if (starting) { if (forLobby.Count == 0 && !writing && !forMe.ContainsKey("cards")) Open(); }
                else if (match > 0) AskTable();
            }
            if (writing || polling) return;
            if (!IsHost) forLobby.Clear();
            if (forLobby.Count > 0 && clock >= nextLobbyWrite) Send(true);
            else if (forMe.Count > 0 && clock >= nextMyWrite) Send(false);
            else if (clock >= nextPoll) Poll();
        }

        private void Poll()
        {
            polling = true;
            service.Get(lobby.Id, lobby.Version, reply => { polling = false; nextPoll = clock + PollEvery * Backoff; Received(reply); });
        }

        private float Backoff => 1 + Math.Min(failures, 5);

        private void Send(bool toLobby)
        {
            writing = true;
            var sent = toLobby ? forLobby : forMe;
            if (toLobby) forLobby = new Dictionary<string, string>(); else forMe = new Dictionary<string, string>();
            Action<LobbyReply> done = reply =>
            {
                writing = false;
                if (reply.Error != null)
                {
                    // try again, unless a newer value is already waiting
                    var waiting = toLobby ? forLobby : forMe;
                    foreach (var pair in sent) if (!waiting.ContainsKey(pair.Key)) waiting[pair.Key] = pair.Value;
                }
                Received(reply);
                if (toLobby) nextLobbyWrite = clock + WriteEvery * Backoff; else nextMyWrite = clock + WriteEvery * Backoff;
            };
            if (toLobby) service.Update(lobby.Id, sent, done); else service.UpdateMe(lobby.Id, sent, done);
        }

        private void Received(LobbyReply reply)
        {
            if (left) return;
            if (reply.Error == "e_not_found" || reply.Error == "e_closed") { Closed = true; return; }
            if (reply.Error != null) { failures++; return; }
            failures = 0;
            if (reply.Lobby != null && reply.Lobby.Version >= lobby.Version) Adopt(reply.Lobby);
        }

        private void Adopt(LobbyState state)
        {
            lobby = state;
            if (state.Member(MyId) == null) { Closed = true; return; }
            foreach (var m in state.Members)
            {
                Sign s;
                if (!signs.TryGetValue(m.Id, out s)) signs[m.Id] = s = new Sign { Beat = m["t"], At = clock };
                if (s.Beat != m["t"]) { s.Beat = m["t"]; s.At = clock; }
                Listen(m, s);
            }

            if (match > 0) ReadLog();
            if (IsHost) foreach (var pair in forLobby) lobby.Data[pair.Key] = pair.Value; // not sent yet
        }

        /// <summary>
        /// Take new decisions from the room. It can be a little behind what the server
        /// told this phone itself. Where the two do not agree, the server is asked.
        /// </summary>
        private void ReadLog()
        {
            if (Number("m", 0) != match) return;
            var all = new StringBuilder();
            for (int i = 0; i < MaxPages && lobby["l" + i] != ""; i++) all.Append(lobby["l" + i]);
            var found = Entries(all.ToString());
            for (int i = 0; i < found.Length; i++)
            {
                if (i < entries.Count && found[i] == entries[i]) continue;
                if (i == fakeAt && found[i] == fake) return;
                if (i < entries.Count || !Add(found[i])) { check = true; return; }
            }
        }

        private static string[] Entries(string text) => text.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);

        private bool Add(string entry)
        {
            var action = MatchAction.Decode(entry);
            if (action == null) return false;
            log.Add(action);
            entries.Add(entry);
            nextNudge = clock + Quiet + MySeat * Apart;
            return true;
        }

        // ---- the server ------------------------------------------------------------------------

        // Phones ask one after the other, so that mostly one call is enough for all.
        private const float Quiet = 47, Soon = .8f, Apart = 1.1f, CheckEvery = 10;

        private void AskTable()
        {
            if (wish != null && log.Count > wishAt) wish = null; // decided
            if (check && clock >= nextCheck) { check = false; nextCheck = clock + CheckEvery; Call(0, ""); }
            else if (wish != null) Call(wishAt, wish);
            else if (waitingFor >= 0 && Behind == 0 && clock >= nextNudge) Call(log.Count, "");
        }

        private void Call(int step, string choice)
        {
            int asked = match, known = log.Count;
            calling = true;
            service.PlayTable(lobby.Id, match, step, choice, reply =>
            {
                calling = false;
                if (left || match != asked) return;
                nextCall = clock + (reply.Error == "busy" ? .3f : 0);
                if (reply.Error == "closed") { Closed = true; return; }
                if (reply.Error != null && reply.Error.StartsWith("e_", StringComparison.Ordinal))
                {
                    failures++;
                    nextCall = clock + Backoff;
                    if (step == 0 && choice == "") { check = true; nextCheck = 0; }
                    return;
                }
                if (reply.Error == "busy") return;
                failures = 0;
                Take(reply, known);
                if (reply.Error == "not_allowed" || reply.Error == "not_yours") { wish = null; check = true; } // this phone sees another match than the server
                if (log.Count == reply.Count) nextNudge = clock + Math.Max(Soon, reply.Wait > 0 ? reply.Wait + 1 : 0) + MySeat * Apart;
            });
        }

        /// <summary>What the server says counts, whatever stands in the room.</summary>
        private void Take(TableReply reply, int known)
        {
            var told = Entries(reply.Log);
            int keep = Math.Min(entries.Count, reply.From);
            while (keep < entries.Count && keep - reply.From < told.Length && entries[keep] == told[keep - reply.From]) keep++;
            bool more = keep - reply.From < told.Length;
            // entries that the server did not have when they were already here are not real
            if (keep < entries.Count && (more || reply.Count < known))
            {
                fakeAt = keep;
                fake = entries[keep];
                log.RemoveRange(keep, log.Count - keep);
                entries.RemoveRange(keep, entries.Count - keep);
                if (Position > keep) MustReplay = true;
            }
            for (int i = keep - reply.From; i >= 0 && i < told.Length; i++) if (!Add(told[i])) return;
        }

        // ---- the match ------------------------------------------------------------------------

        public MatchPlan Plan { get; private set; }
        public int MySeat { get; private set; }
        public bool Online => true;
        /// <summary>Here nothing is decided on a phone.</summary>
        bool IMatchLink.Decides => false;
        /// <summary>The owner of the room: sets it up and starts matches.</summary>
        public bool IsHost => lobby.HostId == MyId;
        public int Position { get; private set; }
        public int Behind => log.Count - Position;
        public bool MustReplay { get; private set; }

        public bool IsAway(int seat)
        {
            var plan = Plan.Seats[seat];
            if (plan.IsAI || plan.Id == MyId) return false;
            return lobby.Member(plan.Id) == null || Silent(plan.Id) > AwayAfter;
        }

        /// <summary>Seconds since this phone last heard from a player.</summary>
        private float Silent(string id)
        {
            Sign s;
            return signs.TryGetValue(id, out s) ? clock - s.At : 0;
        }

        public bool TryNext(out MatchAction action)
        {
            action = Position < log.Count ? log[Position++] : null;
            if (action != null) waitingFor = -1;
            return action != null;
        }

        public void Rewind()
        {
            if (Position > 0 && !MustReplay) check = true; // the list did not fit the match on this phone: is it the server's?
            Position = 0;
            MustReplay = false;
        }

        public void Commit(MatchAction action) => throw new InvalidOperationException("Only the server decides");

        public void Request(int step, string choice)
        {
            wishAt = step;
            wish = choice;
        }

        public void WaitFor(int seat)
        {
            if (waitingFor != seat) { waitingFor = seat; soon = false; }
            // the server plays for computers and missing players, but not faster than the phones can show it
            if (soon || !Plan.Seats[seat].IsAI && !IsAway(seat)) return;
            soon = true;
            nextNudge = Math.Min(nextNudge, clock + Soon + MySeat * Apart);
        }

        // ---- chat -------------------------------------------------------------------

        private int said;
        private readonly Queue<KeyValuePair<int, string>> heard = new Queue<KeyValuePair<int, string>>(); // seat, line

        public void Say(string line)
        {
            int before; string last;
            // after the app was closed, go on counting where the room last heard this phone
            if (said == 0 && QuickChat.Decode(lobby.Member(MyId)?["say"], out before, out last)) said = before;
            forMe["say"] = QuickChat.Encode(++said, line);
        }

        public bool TryHear(out int seat, out string line)
        {
            seat = 0;
            line = null;
            if (heard.Count == 0) return false;
            var next = heard.Dequeue();
            seat = next.Key;
            line = next.Value;
            return true;
        }

        /// <summary>Notice a new line. What was said before this phone came is old news.</summary>
        private void Listen(LobbyMember m, Sign s)
        {
            string now = m["say"], before = s.Said;
            s.Said = now;
            int turn; string line;
            if (before == null || before == now || match == 0 || m.Id == MyId || !QuickChat.Decode(now, out turn, out line)) return;
            int seat = Plan.SeatOf(m.Id);
            if (seat >= 0 && heard.Count < 8) heard.Enqueue(new KeyValuePair<int, string>(seat, line));
        }

        public string Problem => Closed ? "e_closed" : failures >= 3 ? "p_reconnecting" : match == 0 && startProblem != null ? startProblem : match == 0 && !IsHost && Silent(lobby.HostId) > HostGoneAfter ? "p_host_gone" : null;

        /// <summary>For good. If the host leaves, the service picks another one.</summary>
        public void Leave()
        {
            if (left) return;
            left = true;
            if (!Closed) service.Leave(lobby.Id);
        }
    }
}
