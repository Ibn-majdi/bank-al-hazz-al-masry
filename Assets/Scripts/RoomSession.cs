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

    /// <summary>
    /// The only thing the game needs from an online service: a shared notice
    /// board per room. Replies must arrive on Unity's main thread.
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
    }

    /// <summary>
    /// A room and the matches played in it, on one phone. The host writes the
    /// list of decisions to the room; the others read it and write what they
    /// want to do next to their own entry. The same list lets a phone that lost
    /// its connection catch up, and lets a new host continue.
    /// </summary>
    public class RoomSession : IMatchLink
    {
        public const string Protocol = "5";
        public const int PageLength = 1800, MaxPages = 13; // the list of decisions in the room's data: l0, l1, ...
        private const float PollEvery = 1.2f, AliveEvery = 12, KeepEvery = 12, AwayAfter = 38, HostGoneAfter = 32;
        private const float WriteEvery = 1.05f; // the service allows 60 a minute of each kind: the room, and my own entry

        private readonly ILobbyService service;
        private LobbyState lobby;
        private float clock, nextPoll, nextLobbyWrite, nextMyWrite, nextAlive, nextKeep;
        private bool polling, writing, left;
        private int alive, failures;
        private Dictionary<string, string> forLobby = new Dictionary<string, string>(), forMe = new Dictionary<string, string>();

        private class Sign { public string Beat, Said; public float At; }
        private readonly Dictionary<string, Sign> signs = new Dictionary<string, Sign>();

        // the match on this phone
        private int match;                // number of the match being played, 0 = none
        private int finished;             // number of the last match that ended here
        private readonly List<MatchAction> log = new List<MatchAction>();
        private readonly List<string> pages = new List<string>();
        private string text = "";
        private bool wasHost;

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
            new Dictionary<string, string> { { "name", PlayerName.Clean(me.Name) }, { "avatar", me.Avatar }, { "ride", me.Vehicle }, { "cards", me.Cards }, { "theme", me.Theme }, { "look", me.Outfit }, { "say", "" }, { "req", "" }, { "t", "0" } };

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
        public bool CanStart => IsHost && lobby.Members.Count + Computers >= GameConfig.MinPlayingSeats;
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

        public void StartMatch(string[] avatars)
        {
            if (!CanStart) return;
            var plan = PlanFor(lobby, avatars);
            for (int i = 0; i < MaxPages; i++) if (lobby["l" + i] != "") Write("l" + i, "");
            Write("plan", plan.Encode());
            Write("m", (Number("m", 0) + 1).ToString());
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
            ReadLog();
            Rewind();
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

            if (IsHost)
            {
                if (!wasHost && match > 0) ReadLog(); // taking over: continue the list in the room
                foreach (var pair in forLobby) lobby.Data[pair.Key] = pair.Value; // not sent yet
            }
            else if (match > 0) ReadLog();
            wasHost = IsHost;
        }

        /// <summary>Take the list of decisions from the room.</summary>
        private void ReadLog()
        {
            if (Number("m", 0) != match) return;
            var found = new List<string>();
            for (int i = 0; i < MaxPages && lobby["l" + i] != ""; i++) found.Add(lobby["l" + i]);
            string all = string.Join("", found.ToArray());
            if (all.StartsWith(text, StringComparison.Ordinal))
            {
                foreach (string part in all.Substring(text.Length).Split(';')) Add(part);
            }
            else
            {
                // this phone was the host and went on alone: the room's list counts
                MustReplay = Position > 0;
                log.Clear();
                foreach (string part in all.Split(';')) Add(part);
            }
            text = all;
            pages.Clear();
            pages.AddRange(found);
        }

        private void Add(string part)
        {
            var action = part == "" ? null : MatchAction.Decode(part);
            if (action != null) log.Add(action);
        }

        // ---- the match ------------------------------------------------------------------------

        public MatchPlan Plan { get; private set; }
        public int MySeat { get; private set; }
        public bool Online => true;
        public bool IsHost => lobby.HostId == MyId;
        public int Position { get; private set; }
        public int Behind => log.Count - Position;
        public bool MustReplay { get; private set; }
        public bool NearlyFull => pages.Count >= MaxPages - 1;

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
            return action != null;
        }

        public void Rewind() { Position = 0; MustReplay = false; }

        public void Commit(MatchAction action)
        {
            string entry = action.Encode() + ";";
            if (pages.Count == 0 || pages[pages.Count - 1].Length + entry.Length > PageLength && pages.Count < MaxPages) pages.Add("");
            int last = pages.Count - 1;
            pages[last] += entry;
            text += entry;
            log.Add(action);
            Write("l" + last, pages[last]);
        }

        public void Request(int step, string choice)
        {
            forMe["req"] = match + ":" + step + ":" + choice;
            forMe["t"] = (++alive).ToString();
        }

        public bool TryRequest(int seat, int step, out string choice)
        {
            choice = null;
            var m = lobby.Member(Plan.Seats[seat].Id);
            var f = m == null ? new string[0] : m["req"].Split(':');
            if (f.Length != 3 || f[0] != match.ToString() || f[1] != step.ToString()) return false;
            choice = f[2];
            return true;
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

        public string Problem => Closed ? "e_closed" : failures >= 3 ? "p_reconnecting" : !IsHost && Silent(lobby.HostId) > HostGoneAfter ? "p_host_gone" : null;

        /// <summary>For good. If the host leaves, the service picks another one.</summary>
        public void Leave()
        {
            if (left) return;
            left = true;
            if (!Closed) service.Leave(lobby.Id);
        }
    }
}
