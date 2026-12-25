using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace BankAlHazz.Tests
{
    public class OnlineTests
    {
        private readonly LoopbackCloud cloud = new LoopbackCloud(7);
        private readonly List<RoomSession> rooms = new List<RoomSession>();

        private static SeatPlan Me(string name, string avatar) => new SeatPlan { Name = name, Avatar = avatar, Vehicle = "tuktuk", Cards = "sg" };

        private void Run(float seconds) { for (float t = 0; t < seconds; t += .1f) { cloud.Tick(.1f); foreach (var r in rooms.ToList()) r.Tick(.1f); } }

        private RoomSession Create(LoopbackCloud.Phone phone)
        {
            RoomSession room = null;
            RoomSession.Create(phone, Me("منى", "b"), (r, e) => room = r);
            Run(1);
            rooms.Add(room);
            return room;
        }

        private (RoomSession room, string error) Join(LoopbackCloud.Phone phone, string code)
        {
            RoomSession room = null; string error = null;
            RoomSession.Join(phone, code, Me("Omar", "a"), (r, e) => { room = r; error = e; });
            Run(1);
            if (room != null) rooms.Add(room);
            return (room, error);
        }

        private (RoomSession host, RoomSession guest) Match()
        {
            var host = Create(cloud.Connect("h"));
            var guest = Join(cloud.Connect("g"), host.Code).room;
            Run(3);
            host.StartMatch();
            Run(4);
            Assert.True(host.MatchWaiting && guest.MatchWaiting);
            host.OpenMatch();
            guest.OpenMatch();
            return (host, guest);
        }

        private Server.Sitting Kept(RoomSession room) => cloud.Tables.Kept[room.LobbyId];

        /// <summary>What the server waits for.</summary>
        private Ask Next(RoomSession room)
        {
            var referee = new Referee(MatchPlan.Decode(Kept(room).Plan));
            foreach (string part in Kept(room).Log.Split(';').Where(x => x != "")) Assert.True(referee.Take(MatchAction.Decode(part)));
            return referee.Now;
        }

        /// <summary>Whoever is next does the plainest thing. True until the match is over.</summary>
        private bool Move(RoomSession at, params RoomSession[] players)
        {
            var ask = Next(at);
            if (ask == null) return false;
            var on = players.FirstOrDefault(p => p.MySeat == ask.Player.SeatIndex);
            Read(on);
            on.Request(on.Position, ask.Otherwise);
            return true;
        }

        private static List<string> Read(IMatchLink link)
        {
            var got = new List<string>();
            while (link.TryNext(out var a)) got.Add(a.Choice);
            return got;
        }

        [Fact]
        public void A_phrase_is_heard_once_by_the_others_and_never_by_the_speaker()
        {
            var (host, guest) = Match();
            guest.Say("4");
            Run(5);
            Assert.True(host.TryHear(out int seat, out string line));
            Assert.Equal((1, "4"), (seat, line));
            Assert.False(host.TryHear(out _, out _));
            Assert.False(guest.TryHear(out _, out _));
            guest.Say("4"); // the same again is a new phrase
            Run(5);
            Assert.True(host.TryHear(out _, out _));
        }

        [Fact]
        public void After_coming_back_old_phrases_are_silent_and_new_ones_are_heard()
        {
            var (host, guest) = Match();
            host.Say("2"); guest.Say("3");
            Run(5);
            Assert.True(host.TryHear(out _, out _));
            rooms.Remove(guest);
            RoomSession again = null;
            RoomSession.Return(cloud.Connect("g"), host.LobbyId, (r, e) => again = r);
            Run(1);
            rooms.Add(again);
            again.OpenMatch();
            Run(5);
            Assert.False(again.TryHear(out _, out _));
            again.Say("3"); // first of this session, though the room already knows one
            Run(5);
            Assert.True(host.TryHear(out _, out string line));
            Assert.Equal("3", line);
        }

        [Fact]
        public void A_typed_line_arrives_as_it_was_written()
        {
            var (host, guest) = Match();
            guest.Say(QuickChat.Typed("استنى: الدور عليا!"));
            Run(5);
            Assert.True(host.TryHear(out int seat, out string line));
            Assert.Equal((1, "استنى الدور عليا!"), (seat, QuickChat.Words(line)));
        }

        [Theory]
        [InlineData("  يلا   بينا \n نلعب ", "يلا بينا نلعب")]
        [InlineData("<b>hi</b> \"x\" {1}", "bhib x 1")]
        [InlineData("معاك ٣٠٠ جنيه؟", "معاك 300 جنيه؟")]
        [InlineData("رقمي 0100 123 4567 كلمني", "رقمي *** كلمني")]
        [InlineData("يا خوووول", "يا ***")]
        [InlineData("ShIiT man", "*** man")]
        [InlineData("كسبت المكسب وكسرت الكاس", "كسبت المكسب وكسرت الكاس")]
        [InlineData("هههههه", "هههههه")]
        [InlineData("😀", "")]
        public void Typed_text_is_cleaned(string raw, string shown)
        {
            Assert.Equal(shown, QuickChat.Clean(raw));
            Assert.Equal(shown, QuickChat.Clean(QuickChat.Clean(raw))); // the receiver cleans it again
            Assert.Equal(shown != "", QuickChat.Decode("7:=" + raw, out _, out _));
        }

        [Fact]
        public void A_typed_line_never_grows_past_its_limit() =>
            Assert.True(QuickChat.Clean(new string('ا', 300)).Length <= QuickChat.MaxLength);

        [Fact]
        public void Only_known_phrases_and_outfits_come_through()
        {
            foreach (string bad in new[] { null, "", "4", "1:99", "1:-1", "x:1", "1:2:3", "1:=", "1:=  ", ":=a" }) Assert.False(QuickChat.Decode(bad, out _, out _));
            for (int i = 0; i < QuickChat.Count; i++)
            {
                Assert.True(QuickChat.Valid(int.Parse(QuickChat.Answer(QuickChat.Phrase(i), i))));
                Assert.NotEqual("chat_" + i, Localization.Get("chat_" + i));
            }
            foreach (string bad in new[] { null, "", "9000", "0004", "00000", "ab12", "-100" }) Assert.Equal(Wardrobe.Plain, Wardrobe.Clean(bad));
            Assert.Equal("0803", Wardrobe.With(Wardrobe.With("0000", Wardrobe.Bottom, 8), Wardrobe.Glasses, 3));
        }

        [Fact]
        public void Everybody_sees_the_outfit_of_a_player()
        {
            var host = Create(cloud.Connect("h"));
            RoomSession.Join(cloud.Connect("g"), host.Code, new SeatPlan { Name = "a", Avatar = "a", Outfit = "1283" }, (r, e) => rooms.Add(r));
            Run(4);
            host.StartMatch();
            Run(4);
            host.OpenMatch();
            Assert.Equal("1283", host.Plan.Seats[1].Outfit);
            Assert.Equal(Wardrobe.Plain, host.Plan.Seats[0].Outfit);
            Assert.Equal("1283", MatchPlan.Decode(host.Plan.Encode()).Seats[1].Outfit);
        }

        [Fact]
        public void A_guest_joins_with_the_code_in_small_letters()
        {
            var host = Create(cloud.Connect("h"));
            var guest = Join(cloud.Connect("g"), " " + host.Code.ToLower() + " ");
            Run(3);
            Assert.Null(guest.error);
            Assert.Equal(2, host.Members.Count);
            Assert.True(host.IsHost);
            Assert.False(guest.room.IsHost);
        }

        [Fact]
        public void Wrong_codes_and_full_rooms_are_explained()
        {
            Assert.Equal("e_not_found", Join(cloud.Connect("x"), "NOPE99").error);
            var host = Create(cloud.Connect("h"));
            for (int i = 0; i < 3; i++) Assert.Null(Join(cloud.Connect("g" + i), host.Code).error);
            Assert.Equal("e_full", Join(cloud.Connect("late"), host.Code).error);
        }

        [Fact]
        public void Only_the_host_changes_the_settings_and_computers_fill_free_seats()
        {
            var host = Create(cloud.Connect("h"));
            var guest = Join(cloud.Connect("g"), host.Code).room;
            Run(3);
            guest.Set("size", 28);
            host.Set("size", 32);
            host.Set("ai", 3);
            Run(4);
            Assert.Equal(32, guest.BoardSize);
            Assert.Equal(2, guest.Computers);
        }

        [Fact]
        public void Both_phones_get_the_same_plan_and_the_same_decisions()
        {
            var (host, guest) = Match();
            Assert.Equal(host.Plan.Encode(), guest.Plan.Encode());
            Assert.Equal(0, host.MySeat);
            Assert.Equal(1, guest.MySeat);
            Assert.True(Move(host, host, guest));
            Run(3);
            Assert.True(Move(host, host, guest));
            Run(3);
            string all = Kept(host).Log;
            Assert.Equal(2, all.Count(c => c == ';'));
            host.Rewind(); guest.Rewind();
            var seen = Read(host);
            Assert.StartsWith("r", seen[0]);
            Assert.Equal(seen, Read(guest));
        }

        [Fact]
        public void A_wish_arrives_through_a_bad_connection_and_counts_once()
        {
            var (host, guest) = Match();
            cloud.FailureRate = .5f;
            for (int i = 0; i < 12; i++) { for (int t = 0; t < 80 && Kept(host).Log.Count(c => c == ';') == i; t++) { Move(host, host, guest); Run(5); } Run(10); Assert.Equal(i + 1, Kept(host).Log.Count(c => c == ';')); }
        }

        [Fact]
        public void A_phone_that_asks_for_something_forbidden_changes_nothing()
        {
            var (host, guest) = Match();
            var ask = Next(host);
            var on = ask.Player.SeatIndex == 0 ? host : guest;
            on.Request(0, "e"); // before the dice
            Run(3);
            Assert.Equal("", Kept(host).Log);
            on.Request(0, "r");
            Run(3);
            Assert.StartsWith("r~", Kept(host).Log);
        }

        [Fact]
        public void A_host_who_writes_a_match_of_his_own_is_not_believed()
        {
            var (host, guest) = Match();
            for (int i = 0; i < 3; i++) { Move(host, host, guest); Run(3); }
            Read(guest);
            var cheat = cloud.Room(host.Code).Data;
            cloud.Connect("h").Update(host.LobbyId, new Dictionary<string, string> { { "l0", "r~1" + cheat["l0"].Substring(2) } }, r => { });
            Run(15);
            guest.Rewind();
            Assert.Equal(Kept(host).Log.Split(';').Where(x => x != "").Select(x => MatchAction.Decode(x).Choice), Read(guest));
            // a match with something added at its end
            cloud.Connect("h").Update(host.LobbyId, new Dictionary<string, string> { { "l0", Kept(host).Log + "b~~100~~5;" } }, r => { });
            Run(3);
            Read(guest);
            guest.WaitFor(0);
            Run(60);
            Assert.True(guest.MustReplay);
            guest.Rewind();
            Run(30); // the room still says so
            Assert.Equal(Kept(host).Log.Count(c => c == ';'), Read(guest).Count);
            Assert.False(guest.MustReplay);
        }

        [Fact]
        public void A_whole_match_survives_a_bad_connection()
        {
            cloud.FailureRate = .1f;
            RoomSession host = null, guest = null;
            for (int i = 0; host == null; i++) { RoomSession.Create(cloud.Connect("h" + i), Me("x", "a"), (r, e) => host = host ?? r); Run(1); }
            rooms.Add(host);
            for (int i = 0; guest == null; i++) { RoomSession.Join(cloud.Connect("g" + i), host.Code, Me("y", "b"), (r, e) => guest = guest ?? r); Run(1); }
            rooms.Add(guest);
            host.Set("minutes", 15); host.Set("ai", 2);
            Run(5);
            host.StartMatch();
            for (int i = 0; !host.MatchWaiting; i++) { Assert.True(i < 20); Run(5); }
            Run(5);
            Assert.Equal(1, Kept(host).Match);
            host.OpenMatch(); guest.OpenMatch();
            for (int i = 0; ; i++)
            {
                Assert.True(i < 3000);
                var ask = Next(host);
                if (ask == null) break;
                foreach (var r in new[] { host, guest }) { Read(r); r.WaitFor(ask.Player.SeatIndex); if (r.MySeat == ask.Player.SeatIndex) r.Request(r.Position, ask.Otherwise); }
                Run(2);
            }
            Run(20);
            host.Rewind(); guest.Rewind();
            Assert.Equal(Read(host), Read(guest));
            Assert.Equal(Kept(host).Log.Count(c => c == ';'), host.Position);
            Assert.True(cloud.LongestValue <= 1800);
            Assert.True(cloud.MostKeys <= 20);
        }

        [Fact]
        public void The_server_goes_on_without_somebody_who_left()
        {
            var (host, guest) = Match();
            host.Leave();
            rooms.Remove(host);
            Run(4);
            Assert.True(guest.IsHost);
            for (int i = 0; i < 40 && Kept(guest).Log.Count(c => c == ';') < 12; i++)
            {
                var ask = Next(guest);
                Read(guest); guest.WaitFor(ask.Player.SeatIndex);
                if (ask.Player.SeatIndex == 1) guest.Request(guest.Position, ask.Otherwise);
                Run(3);
            }
            Assert.True(Kept(guest).Log.Count(c => c == ';') >= 12);
            Assert.False(guest.MustReplay);
        }

        [Fact]
        public void Someone_who_returns_reads_the_match_from_its_start()
        {
            var (host, guest) = Match();
            for (int i = 0; i < 6; i++) { Move(host, host, guest); Run(3); }
            int made = Kept(host).Log.Count(c => c == ';');
            rooms.Remove(guest); // the app was closed
            Assert.False(host.IsAway(1));
            Run(55);
            Assert.True(host.IsAway(1));
            RoomSession back = null;
            RoomSession.Return(cloud.Connect("g"), guest.LobbyId, (r, e) => back = r);
            Run(1);
            rooms.Add(back);
            Assert.True(back.MatchWaiting);
            back.OpenMatch();
            Assert.Equal(made, Read(back).Count);
            Run(18);
            Assert.False(host.IsAway(1));
        }

        [Fact]
        public void A_silent_host_is_reported_in_the_room()
        {
            var host = Create(cloud.Connect("h"));
            var guest = Join(cloud.Connect("g"), host.Code).room;
            Run(3);
            rooms.Remove(host);
            Run(50);
            Assert.Equal("p_host_gone", guest.Problem);
            rooms.Add(host);
            Run(18);
            Assert.Null(guest.Problem);
        }

        [Fact]
        public void A_stranger_cannot_enter_during_a_match_but_can_after_it()
        {
            var (host, guest) = Match();
            Assert.Equal("e_started", Join(cloud.Connect("x"), host.Code).error);
            host.CloseMatch();
            Run(4);
            Assert.Null(Join(cloud.Connect("y"), host.Code).error);
            Run(4);
            // the first match is not over for the server, but its room is free again
            host.StartMatch();
            guest.CloseMatch();
            Run(4);
            Assert.True(host.MatchWaiting && guest.MatchWaiting);
            guest.OpenMatch();
            Assert.Equal(0, guest.Behind); // nothing left over from the first match
        }

        [Theory]
        [InlineData("")]
        [InlineData("40|60")]
        [InlineData("41|60|1|0,a,b,c|0,a,b,c")]
        [InlineData("40|999|1|0,a,b,c|0,a,b,c")]
        [InlineData("40|60|1|0,a|0,a,b,c")]
        public void A_broken_plan_is_refused(string text) => Assert.Null(MatchPlan.Decode(text));

        [Theory]
        [InlineData("h12", true)]
        [InlineData("s12", true)]
        [InlineData("f12", true)]
        [InlineData("d12", true)]
        [InlineData("h-1", false)]
        [InlineData("h40", false)]
        [InlineData("z3", false)]
        [InlineData("r", false)]
        [InlineData("", false)]
        public void Property_choices_are_checked(string choice, bool good) => Assert.Equal(good, MatchAction.IsProperty(choice, out _, out _));

        [Fact]
        public void Names_keep_only_letters_the_font_has() => Assert.Equal("أحمد Ali 7", PlayerName.Clean("  أحمد 😀  <Ali> 7"));

        [Fact]
        public void The_reply_of_the_server_is_read()
        {
            var r = TableReply.Read(200, MiniJson.Parse("{\"output\":{\"cash\":[1500,1300],\"count\":2,\"error\":null,\"from\":1,\"log\":\"e~~3~~5;\",\"match\":4,\"otherwise\":\"r\",\"over\":true,\"seat\":1,\"wait\":45}}"));
            Assert.Equal((null, 4, 1, 2, "e~~3~~5;", 1, "r", 45, true), (r.Error, r.Match, r.From, r.Count, r.Log, r.Seat, r.Otherwise, r.Wait, r.Over));
        }

        [Fact]
        public void Json_reads_back_what_it_wrote_and_refuses_nonsense()
        {
            var d = new Dictionary<string, object> { { "a", "س \"x\"\n\\" }, { "b", new List<object> { 1.5, true, null, new Dictionary<string, object>() } } };
            Assert.Equal(MiniJson.Write(d), MiniJson.Write(MiniJson.Parse(MiniJson.Write(d))));
            Assert.Equal("é", MiniJson.At(MiniJson.Parse(" { \"k\" : {\"v\":\"\\u00e9\"} } "), "k", "v"));
            foreach (string bad in new[] { "", "{", "{\"a\":}", "[1,]x", "\"abc", "<html>", null }) Assert.Null(MiniJson.Parse(bad));
        }

        [Fact]
        public void The_same_seed_starts_the_same_match()
        {
            Func<int, string> start = seed =>
            {
                var g = new GameManager();
                var board = new Board();
                g.Initialize(board, new Bank(), new Dice(), new LuckDeck(), new CourtDeck(), new Auction(), new Trade());
                g.ExternalTurnControl = true;
                g.StartMatch(Enumerable.Range(0, 4).Select(i => new Player { SeatIndex = i, DisplayName = "p" + i }).ToList(), 60, 40, seed);
                return g.CurrentPlayer.SeatIndex + "/" + g.Fingerprint();
            };
            Assert.Equal(start(5), start(5));
            Assert.True(Enumerable.Range(1, 30).Select(start).Distinct().Count() > 1);
        }
    }
}
