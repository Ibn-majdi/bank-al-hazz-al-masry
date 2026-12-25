// A lobby service in memory, with several phones on it, late replies and
// failing requests. It follows the rules the real one has: only the host may
// write the room, a phone writes only itself, and the room gets a new host when
// the old one leaves.
using System;
using System.Collections.Generic;
using System.Linq;
using BankAlHazz;

public class LoopbackCloud
{
    private readonly Dictionary<string, LobbyState> rooms = new();
    private readonly List<(float at, Action go)> mail = new();
    private readonly Random rng;
    private float now;
    public float FailureRate, Delay = .15f;
    public int Calls, Requests, LongestValue, MostKeys;

    public LoopbackCloud(int seed) { rng = new Random(seed); Tables = new Store(this); }
    public Phone Connect(string id) => new Phone(this, id);
    public LobbyState Room(string code) => rooms.Values.First(r => r.Code == code);

    public void Tick(float dt)
    {
        now += dt;
        foreach (var m in mail.Where(m => m.at <= now).ToList()) { mail.Remove(m); m.go(); }
    }

    private void Put(Dictionary<string, string> into, Dictionary<string, string> data)
    {
        foreach (var p in data) { into[p.Key] = p.Value; LongestValue = Math.Max(LongestValue, p.Value.Length); }
        MostKeys = Math.Max(MostKeys, into.Count);
    }

    private static LobbyState Copy(LobbyState r) => new LobbyState
    {
        Id = r.Id, Code = r.Code, HostId = r.HostId, Version = r.Version, Data = new Dictionary<string, string>(r.Data),
        Members = r.Members.Select(m => new LobbyMember { Id = m.Id, Data = new Dictionary<string, string>(m.Data) }).ToList()
    };

    public readonly Store Tables;

    public class Store : BankAlHazz.Server.ITableStore
    {
        private readonly LoopbackCloud cloud;
        public readonly Dictionary<string, BankAlHazz.Server.Sitting> Kept = new();
        public Store(LoopbackCloud c) { cloud = c; }
        public long Now => 1_000_000 + (long)(cloud.now * 1000);
        private static BankAlHazz.Server.Sitting Copy(BankAlHazz.Server.Sitting s) => new() { Match = s.Match, Host = s.Host, Plan = s.Plan, Log = s.Log, Started = s.Started, Last = s.Last, Batch = s.Batch, Away = s.Away, Over = s.Over, Lock = s.Lock };
        public System.Threading.Tasks.Task<BankAlHazz.Server.Sitting> Load(string room) => System.Threading.Tasks.Task.FromResult(Kept.TryGetValue(room, out var s) ? Copy(s) : null);
        public System.Threading.Tasks.Task<bool> Save(string room, BankAlHazz.Server.Sitting s)
        {
            bool free = !Kept.TryGetValue(room, out var old) || old.Lock == s.Lock;
            if (free) { Kept[room] = Copy(s); Kept[room].Lock = ((old == null ? 0 : int.Parse(old.Lock)) + 1).ToString(); }
            return System.Threading.Tasks.Task.FromResult(free);
        }
        public System.Threading.Tasks.Task<LobbyState> Room(string room) => System.Threading.Tasks.Task.FromResult(cloud.rooms.TryGetValue(room, out var r) ? r : null);
        public System.Threading.Tasks.Task Show(string room, string host, Dictionary<string, string> data)
        {
            if (cloud.rooms.TryGetValue(room, out var r)) { cloud.Put(r.Data, data); r.Version++; }
            return System.Threading.Tasks.Task.CompletedTask;
        }
    }

    public class Phone : ILobbyService
    {
        private readonly LoopbackCloud cloud;
        public bool Offline;
        public Phone(LoopbackCloud c, string id) { cloud = c; MyId = id; }
        public string MyId { get; }

        // The request arrives after one delay and the reply after another; either can be lost.
        private void Ask(Func<LobbyReply> work, Action<LobbyReply> done)
        {
            cloud.Requests++;
            float there = cloud.now + cloud.Delay * (.5f + (float)cloud.rng.NextDouble());
            bool lost = cloud.rng.NextDouble() < cloud.FailureRate, replyLost = cloud.rng.NextDouble() < cloud.FailureRate / 2;
            cloud.mail.Add((there, () =>
            {
                var reply = lost || Offline ? new LobbyReply { Error = "e_network" } : work();
                if (reply.Lobby != null) reply.Lobby = Copy(reply.Lobby);
                if (replyLost) reply = new LobbyReply { Error = "e_network" };
                cloud.mail.Add((cloud.now + cloud.Delay * (float)cloud.rng.NextDouble(), () => done?.Invoke(reply)));
            }));
        }

        private LobbyReply With(string id, Func<LobbyState, string> work)
        {
            if (!cloud.rooms.TryGetValue(id, out var r) || r.Member(MyId) == null) return new LobbyReply { Error = "e_not_found" };
            string error = work(r);
            if (error == null) r.Version++;
            return new LobbyReply { Error = error, Lobby = r };
        }

        private void Put(Dictionary<string, string> into, Dictionary<string, string> data) => cloud.Put(into, data);

        public void Create(int max, Dictionary<string, string> data, Dictionary<string, string> mine, Action<LobbyReply> done) => Ask(() =>
        {
            var r = new LobbyState { Id = "id" + cloud.rooms.Count, Code = "ROOM" + (10 + cloud.rooms.Count), HostId = MyId, Version = 1 };
            Put(r.Data, data);
            r.Members.Add(new LobbyMember { Id = MyId, Data = new Dictionary<string, string>(mine) });
            cloud.rooms[r.Id] = r;
            return new LobbyReply { Lobby = r };
        }, done);

        public void Join(string code, Dictionary<string, string> mine, Action<LobbyReply> done) => Ask(() =>
        {
            var r = cloud.rooms.Values.FirstOrDefault(x => x.Code == code);
            if (r == null) return new LobbyReply { Error = "e_not_found" };
            if (r.Member(MyId) != null) return new LobbyReply { Error = "e_already" };
            if (r.Members.Count >= 4) return new LobbyReply { Error = "e_full" };
            r.Members.Add(new LobbyMember { Id = MyId, Data = new Dictionary<string, string>(mine) });
            r.Version++;
            return new LobbyReply { Lobby = r };
        }, done);

        public void Get(string id, int known, Action<LobbyReply> done) => Ask(() =>
            cloud.rooms.TryGetValue(id, out var r) && r.Member(MyId) != null ? new LobbyReply { Lobby = r.Version == known ? null : r } : new LobbyReply { Error = "e_not_found" }, done);

        public void Update(string id, Dictionary<string, string> data, Action<LobbyReply> done)
        {
            var sent = new Dictionary<string, string>(data);
            Ask(() => With(id, r => { if (r.HostId != MyId) return "e_other"; Put(r.Data, sent); return null; }), done);
        }

        public void UpdateMe(string id, Dictionary<string, string> mine, Action<LobbyReply> done)
        {
            var sent = new Dictionary<string, string>(mine);
            Ask(() => With(id, r => { Put(r.Member(MyId).Data, sent); return null; }), done);
        }

        public void KeepAlive(string id) { }

        // The real server code, on this cloud's rooms and clock.
        public void OpenTable(string id, Action<TableReply> done) => Table(t => t.Open(id, MyId), done);
        public void PlayTable(string id, int match, int step, string choice, Action<TableReply> done) => Table(t => t.Play(id, MyId, match, step, choice), done);

        private void Table(Func<BankAlHazz.Server.Table, System.Threading.Tasks.Task<TableReply>> work, Action<TableReply> done)
        {
            TableReply answer = null;
            cloud.Calls++;
            Ask(() => { answer = work(new BankAlHazz.Server.Table(cloud.Tables)).Result; return new LobbyReply(); }, r => done(r.Error != null ? new TableReply { Error = r.Error } : answer));
        }

        public void Leave(string id) => Ask(() => With(id, r =>
        {
            r.Members.Remove(r.Member(MyId));
            if (r.Members.Count == 0) cloud.rooms.Remove(id);
            else if (r.HostId == MyId) r.HostId = r.Members[0].Id;
            return null;
        }), null);
    }
}
