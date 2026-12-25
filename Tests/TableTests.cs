using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BankAlHazz.Server;
using Xunit;

namespace BankAlHazz.Tests
{
    /// <summary>The table on the server, with a store in memory instead of Unity's.</summary>
    public class TableTests
    {
        private class Store : ITableStore
        {
            public long Now { get; set; } = 1_000_000;
            public LobbyState Lobby = new LobbyState { Id = "r", Code = "CODE", HostId = "h" };
            public Sitting Kept;
            public int Saves, Shown;
            public Action BeforeSave;
            public bool ShowFails;

            private static Sitting Copy(Sitting s) => s == null ? null : new Sitting { Match = s.Match, Host = s.Host, Plan = s.Plan, Log = s.Log, Started = s.Started, Last = s.Last, Batch = s.Batch, Away = s.Away, Over = s.Over, Lock = s.Lock };
            public Task<Sitting> Load(string room) => Task.FromResult(Copy(Kept));
            public Task<bool> Save(string room, Sitting s)
            {
                var first = BeforeSave; BeforeSave = null; first?.Invoke();
                if (Kept != null && s.Lock != Kept.Lock) return Task.FromResult(false);
                Kept = Copy(s);
                Kept.Lock = (++Saves).ToString();
                return Task.FromResult(true);
            }
            public Task<LobbyState> Room(string room) => Task.FromResult(room == "r" ? Lobby : null);
            public Task Show(string room, string host, Dictionary<string, string> data)
            {
                if (ShowFails) return Task.CompletedTask;
                Shown++;
                foreach (var d in data) { Assert.True(d.Value.Length <= 2048); Lobby.Data[d.Key] = d.Value; }
                return Task.CompletedTask;
            }
        }

        private readonly Store store = new Store();
        private readonly Table table;
        private static readonly string[] People = { "h", "g", "i", "j" };

        public TableTests() { table = new Table(store); }

        private TableReply Open(int people = 2, int computers = 0, int minutes = 15, int size = 40)
        {
            foreach (string id in People.Take(people)) store.Lobby.Members.Add(new LobbyMember { Id = id, Data = { ["name"] = id, ["cards"] = "sg" } });
            store.Lobby.Data["v"] = RoomSession.Protocol;
            store.Lobby.Data["ai"] = computers.ToString(); store.Lobby.Data["minutes"] = minutes.ToString(); store.Lobby.Data["size"] = size.ToString();
            return table.Open("r", "h").Result;
        }

        private TableReply Play(string who, TableReply at, string choice) => table.Play("r", who, at.Match, at.Count, choice).Result;
        private static string Turn(TableReply r) => People[r.Seat];
        private string ShownLog => string.Concat(Enumerable.Range(0, RoomSession.MaxPages).Select(i => store.Lobby["l" + i]));

        [Theory]
        [InlineData(2, 0, 15, 40)]
        [InlineData(4, 0, 60, 40)]
        [InlineData(2, 2, 30, 28)]
        [InlineData(1, 3, 45, 32)]
        public void A_whole_match_reaches_its_end_and_the_room_shows_all_of_it(int people, int computers, int minutes, int size)
        {
            var rng = new Random(people * 100 + minutes);
            var at = Open(people, computers, minutes, size);
            Assert.Null(at.Error);
            string[] wishes = { "b", "h1", "h3", "t1", "m5", "ks", "ka", "kg3", "+10", "+50", "s1", "f3", "u5" };
            int calls = 0;
            while (!at.Over)
            {
                Assert.True(++calls < 5000);
                store.Now += 4000;
                string who = at.Seat < people ? Turn(at) : "h", wish = at.Seat < people ? wishes[rng.Next(wishes.Length)] : "";
                var next = Play(who, at, wish);
                if (next.Error == "not_allowed") next = Play(who, at, at.Otherwise);
                Assert.Null(next.Error);
                Assert.True(next.Count > at.Count);
                Assert.True(next.Count - at.Count <= Table.MostAtOnce);
                at = next;
            }
            Assert.Equal(store.Kept.Log, ShownLog);
            var again = new Referee(MatchPlan.Decode(store.Lobby["plan"]));
            foreach (string part in ShownLog.Split(';').Where(x => x != "")) Assert.True(again.Take(MatchAction.Decode(part)));
            Assert.Null(again.Now);
            Assert.True(again.Game.MatchOver);
            Assert.True(Play("h", at, "r").Over); // and it stays over
        }

        [Fact]
        public void Nobody_plays_for_another_and_nothing_against_the_rules_goes_through()
        {
            var at = Open();
            string on = Turn(at), other = on == "h" ? "g" : "h";
            Assert.Equal("not_yours", Play(other, at, "r").Error);
            Assert.Equal("closed", Play("stranger", at, "r").Error);
            foreach (string bad in new[] { "e", "b", "a", "h1", "kz", "+50", "r~ff", "r;r", "x", "m99" }) Assert.Equal("not_allowed", Play(on, at, bad).Error);
            Assert.Equal("", store.Kept.Log);
            Assert.Null(Play(on, at, "r").Error);
            Assert.NotEqual("", store.Kept.Log);
        }

        [Fact]
        public void Only_the_owner_opens_a_match_and_never_alone()
        {
            Assert.Equal("too_few", Open(1).Error);
            store.Lobby.Members.Add(new LobbyMember { Id = "g" });
            Assert.Equal("not_host", table.Open("r", "g").Result.Error);
            Assert.Equal("closed", table.Open("r", "stranger").Result.Error);
            Assert.Equal("closed", table.Open("nowhere", "h").Result.Error);
            Assert.Equal("closed", table.Play("r", "h", 1, 0, "r").Result.Error);
            Assert.Null(table.Open("r", "h").Result.Error);
        }

        [Fact]
        public void The_same_wish_twice_counts_once()
        {
            var at = Open();
            var first = Play(Turn(at), at, "r");
            var again = Play(Turn(at), at, "r"); // the first reply got lost
            Assert.Equal("early", again.Error);
            Assert.Equal(first.Log, again.Log);
        }

        [Fact]
        public void Two_calls_at_the_same_moment_do_not_lose_a_decision()
        {
            var at = Open();
            string on = Turn(at);
            store.BeforeSave = () => Play(on, at, "r");
            Assert.Equal("early", Play(on, at, "r").Error);
            Assert.Single(store.Kept.Log.Split(';'), x => x != "");
        }

        [Fact]
        public void A_late_player_is_played_for_until_they_come_back()
        {
            var at = Open();
            string on = Turn(at), other = on == "h" ? "g" : "h";
            Assert.Equal("early", Play(other, at, "").Error);
            Assert.Equal(GameConfig.TurnTimerSeconds + Table.Patience, at.Wait);
            store.Now += (at.Wait + 1) * 1000;
            var next = Play(other, at, "");
            Assert.Null(next.Error);
            Assert.StartsWith("r~", next.Log);
            Assert.Equal(at.Seat.ToString(), store.Kept.Away);
            Assert.True(next.Count > at.Count);
            Play(on, next, "");
            Assert.Equal("", store.Kept.Away);
        }

        [Fact]
        public void Who_left_the_room_is_not_waited_for()
        {
            var at = Open();
            string on = Turn(at), other = on == "h" ? "g" : "h";
            store.Lobby.Members.RemoveAll(m => m.Id == on);
            Assert.True(Play(other, at, "").Count > 0);
        }

        [Fact]
        public void Two_phones_that_nudge_move_the_match_only_once()
        {
            var at = Open(1, 3);
            for (int i = 0; at.Seat == 0; i++) at = Play("h", at, at.Otherwise);
            store.Lobby.Members.Add(new LobbyMember { Id = "g" });
            var first = Play("h", at, "");
            Assert.Equal((first.Count, "early"), (Play("h", at, "").Count, Play("h", at, "").Error));
        }

        [Fact]
        public void A_phone_with_other_rules_cannot_open_a_match()
        {
            Open(2);
            store.Lobby.Data["plan"] = ""; store.Lobby.Data["v"] = "1";
            Assert.Equal("version", table.Open("r", "h").Result.Error);
        }

        [Fact]
        public void What_the_room_could_not_show_comes_with_the_next_decision()
        {
            var at = Open();
            store.ShowFails = true;
            at = Play(Turn(at), at, "r");
            store.ShowFails = false;
            Assert.NotEqual(store.Kept.Log, ShownLog);
            Play(Turn(at), at, at.Otherwise);
            Assert.Equal(store.Kept.Log, ShownLog);
        }

        [Fact]
        public void A_new_match_in_the_same_room_starts_clean()
        {
            var at = Open();
            at = Play(Turn(at), at, "r");
            var again = table.Open("r", "h").Result; // the first reply got lost, or two taps
            Assert.Equal((at.Match, at.Count), (again.Match, again.Count));
            store.Lobby.Data["plan"] = ""; // everybody went back to the room
            var second = table.Open("r", "h").Result;
            Assert.Equal(at.Match + 1, second.Match);
            Assert.Equal("", ShownLog);
            Assert.Equal("closed", Play("h", at, "r").Error);
        }

        [Fact]
        public void The_clock_of_the_server_ends_the_match()
        {
            var at = Open();
            store.Now += 16 * 60_000;
            for (int i = 0; !at.Over; i++) { Assert.True(i < 60); at = Play(Turn(at), at, at.Otherwise); }
        }
    }
}
