// Plays online matches with several phones in one process, each with its own
// screen, pressing random buttons on all of them. They must agree at the end.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BankAlHazz;
using BankAlHazz.UI;
using UnityEngine;
using UnityEngine.UI;

static class OnlineRun
{
    class Phone
    {
        public LoopbackCloud.Phone Net; public RoomSession Room; public RectTransform Root; public int Idle, Reading, FastForwards; public bool Gone;
        public MatchScreen Screen => World.Active(new Transform[] { Root }).SelectMany(t => t.gameObject.parts).OfType<MatchScreen>().FirstOrDefault();
        public T Field<T>(string n) => (T)typeof(MatchScreen).GetField(n, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(Screen);
        public GameManager Game => Screen.GetComponent<GameManager>();
        public Transform Find(string n) => World.Active(new Transform[] { Root }).LastOrDefault(t => t.gameObject.name == n);
        public bool Over => Find("icon_trophy") != null && Find("icon_trophy").parent.gameObject.name == "body";
    }

    /// <summary>All characters through every movement, 12 pictures a second, to judge how alive they look.</summary>
    public static void Poses(Action<string> shot)
    {
        App.Instance.ShowMenu(); World.Frame();
        var app = World.Active(World.Roots).First(t => t.gameObject.name == "SafeArea");
        foreach (var k in app.kids) k.gameObject.SetActive(false);
        var root = Ui.Fill(app, "poses"); Ui.Paint(root, "ui_glow", UITheme.Primary50).sprite = null;
        var figures = Enumerable.Range(0, 5).Select(i => LiveFigure.Bust(root, MenuScreen.Avatars[i], -160 - i % 3 * 330, 20 - i / 3 * 500, 440, 560, new[] { "0000", "1312", "2583", "4171", "0000" }[i])).ToList();
        var window = Ui.Node(root, "window", 480, 0, 900, 1000); window.gameObject.AddComponent<RectMask2D>();
        var room = Ui.Node(window, "room", 330, -260, 1920, 1280); Ui.Img(room, "board_scene_concept", 0, 0, 1920, 1280); var banker = LiveFigure.Banker(room, 1.25f);
        for (int f = 0; f < 270; f++)
        {
            if (f == 20) { figures.ForEach(x => x.Wave()); banker.Nod(); banker.Wave(); banker.Talk(2); figures.ForEach(x => x.Talk(2)); }
            if (f == 80) figures.ForEach(x => x.Cheer());
            if (f >= 110 && f % 40 == 30) figures.ForEach(x => x.Feel(new[] { Mood.Sad, Mood.Gloat, Mood.Proud, Mood.Angry }[(f - 110) / 40], 1.2f));
            World.Frame();
            if (f % 2 == 0) shot("p" + f.ToString("000"));
        }
    }

    private static string State(GameManager g) => $"running {g.MatchRunning}, winner {g.Winner?.SeatIndex}, " + string.Join(" ", g.Players.Select(p => $"{p.SeatIndex}:{p.Cash}@{p.Position}{(p.InJail ? "j" : "")}/{p.Cards}/{string.Join(",", p.Properties.Select(q => q.Price + (q.IsMortgaged ? "m" : "") + (q.HasHotel ? "H" : q.Houses > 0 ? "h" + q.Houses : "")))}"));

    /// <summary>The server's referee must accept every decision that was made on the screens, and come to the same end.</summary>
    public static void Judge(MatchPlan plan, IEnumerable<MatchAction> decisions, GameManager screen)
    {
        var referee = new Referee(plan); int at = 0;
        foreach (var a in decisions) { if (!referee.Take(a)) throw new Exception($"The referee refused decision {at}: {a.Choice}"); at++; }
        // alone against the computer, the screen stops at once when the person is bankrupt; the referee has already passed the turn on
        bool alone = screen.MatchRunning && screen.Players.All(p => p.SeatIndex != 0);
        if (alone) screen.EndTurn();
        if ((referee.Now != null) != screen.MatchRunning || !alone && screen.MatchRunning || referee.Game.Fingerprint() != screen.Fingerprint()) throw new Exception($"The referee is somewhere else after {at} decisions: waiting for {referee.Now?.Player.SeatIndex}, {State(referee.Game)}; the screen {State(screen)}; last {string.Join(" ", decisions.TakeLast(4).Select(a => a.Encode()))}");
        Console.WriteLine($"ok referee: {at} decisions" + (alone ? ", until the person was bankrupt" : ""));
    }

    public static void Go(string story, System.Random rng, Action<string> shot)
    {
        var cloud = new LoopbackCloud(rng.Next()) { FailureRate = story == "badnet" ? .25f : 0 };
        var names = new[] { "أحمد", "منى", "Omar", "سارة" };
        int count = story == "two" || story == "rejoin" ? 2 : story == "badnet" ? 3 : 4;
        var phones = Enumerable.Range(0, count).Select(i => new Phone { Net = cloud.Connect("p" + i) }).ToList();

        void Frame() { World.Frame(); cloud.Tick(Time.deltaTime); foreach (var p in phones) if (!p.Gone && p.Room != App.Instance.Room) p.Room?.Tick(Time.deltaTime); }
        void Until(Func<bool> done, string what) { for (int i = 0; !done(); i++) { Frame(); if (i > 4000) throw new Exception("Waited too long: " + what); } }
        void Press(Transform root, string label)
        {
            var b = World.Active(new[] { root }).Last(t => t.gameObject.GetComponent<Button>() != null && t.kids.Any(k => k.gameObject.GetComponent<Text>()?.text == ArabicShaper.Shape(Localization.Get(label))));
            b.gameObject.GetComponent<Button>().onClick.go(); Frame();
        }
        Transform app = World.Active(World.Roots).First(t => t.gameObject.name == "SafeArea");

        // the first phone goes through the real screens
        App.Instance.Service = phones[0].Net;
        App.Instance.ShowOnline(); Frame(); Frame();
        Press(app, "create_room"); if (App.Instance.Room != null) throw new Exception("A room without a name");
        World.Active(new[] { app }).First(t => t.gameObject.GetComponent<Button>() != null && ((RectTransform)t).rect.width > 860 && ((RectTransform)t).rect.width < 880).gameObject.GetComponent<Button>().onClick.go(); Frame(); Frame();
        for (int i = 0; i < 26; i++) Frame();
        shot("20-online");
        void Create() { if (World.Active(new[] { app }).Any(t => t.gameObject.GetComponent<Text>()?.text == ArabicShaper.Shape(Localization.Get("create_room")))) Press(app, "create_room"); }
        for (int i = 0; App.Instance.Room == null; i++) { if (i % 60 == 0) Create(); Frame(); if (i > 3000) throw new Exception("No room"); }
        phones[0].Room = App.Instance.Room;
        for (int i = 0; i < 40; i++) Frame();
        shot("21-room-alone");
        for (int i = 1; i < count; i++)
        {
            var p = phones[i];
            while (p.Room == null) { bool back = false; RoomSession.Join(p.Net, phones[0].Room.Code.ToLower(), new SeatPlan { Name = names[i], Avatar = MenuScreen.Avatars[i], Vehicle = Account.Store.Where(v => v.Shelf == StoreShelf.Vehicles).ElementAt(i + 2).Id, Cards = "xa", Outfit = "13" + i + "2" }, (r, e) => { p.Room = r; back = true; }); Until(() => back, "join"); if (p.Room == null && cloud.Room(phones[0].Room.Code).Member("p" + i) != null) { back = false; RoomSession.Return(p.Net, phones[0].Room.LobbyId, (r, e) => { p.Room = r; back = true; }); Until(() => back, "return"); } }
        }
        Until(() => phones[0].Room.Members.Count == count, "everyone in the room");
        phones[0].Room.Set("minutes", 15); if (count < 4) phones[0].Room.Set("ai", 1);
        for (int i = 0; i < 60; i++) Frame();
        shot("22-room-full");
        App.Instance.Room = phones[1].Room; App.Instance.ShowOnline(); for (int i = 0; i < 30; i++) Frame(); shot("23-room-guest");

        // the match: each phone gets a screen of its own
        App.Instance.Room = null; App.Instance.ShowMenu();
        phones[0].Room.StartMatch();
        void Open(Phone p) { Until(() => p.Room.MatchWaiting, "the match"); p.Room.OpenMatch(); p.Root = Ui.Fill(app, "phone"); p.Root.gameObject.AddComponent<MatchScreen>().Link = p.Room; Frame(); }
        foreach (var p in phones) Open(p);
        app.kids[0].gameObject.SetActive(false); // the menu under them

        // a ready phrase reaches everybody else once, and shows
        int said = 0; var saidWhere = new HashSet<string>(); void Heard() { foreach (var p in phones.Skip(1).Take(2)) foreach (string where in new[] { "talk", "bubble" }) if (!p.Gone && p.Find(where) != null && World.Active(new[] { p.Find(where) }).Any(t => t.gameObject.GetComponent<Text>()?.text.Contains(ArabicShaper.Shape("معلم")) == true)) { said++; saidWhere.Add(where); } }
        int frame = 0; bool changed = false, returned = false; int awayAt = 0; string dropped = "";
        for (; phones.Any(p => !p.Gone && !p.Over); frame++)
        {
            if (frame > 200000) throw new Exception("The match never ended");
            Frame();
            if (frame == 50 && story != "badnet")
            {
                // the last phone, which the pictures show, mutes somebody and changes its mind
                var quiet = phones[phones.Count - 1];
                void Do(string m) => typeof(MatchScreen).GetMethod(m, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(quiet.Screen, null);
                var silenced = (HashSet<Player>)typeof(MatchScreen).GetField("mutedPlayers", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(quiet.Screen);
                void Tap() => World.Active(new[] { quiet.Find("phrase-box") }).First(t => t.gameObject.name == "mute").gameObject.GetComponent<Button>().onClick.go();
                Do("OpenPhrases"); Tap(); if (silenced.Count != 1) throw new Exception("Not muted");
                shot("mute-" + story); Tap(); if (silenced.Count != 0) throw new Exception("Still muted"); Do("ClosePhrases");
            }
            if (frame == 60) typeof(MatchScreen).GetMethod("Send", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(phones[0].Screen, new object[] { "=هات الفلوس يا معلم، الدور عليك دلوقتي" });
            if (frame < 900) Heard();
            if (frame == 899 && story != "badnet" && said == 0) throw new Exception("Nobody heard the phrase");
            if (frame == 900) { foreach (var p in phones) p.Root.gameObject.SetActive(p == phones[1]); shot("24-guest-match"); foreach (var p in phones) p.Root.gameObject.SetActive(true); }
            if (!changed && frame > 6000)
            {
                changed = true; awayAt = frame;
                if (story == "hostleaves") { phones[0].Room.Leave(); UnityEngine.Object.Destroy(phones[0].Root.gameObject); phones[0].Gone = true; dropped = "host left"; }
                if (story is "rejoin" or "badnet") { var p = phones[1]; p.Net.Offline = true; UnityEngine.Object.Destroy(p.Root.gameObject); p.Gone = true; dropped = "guest lost"; }
                if (story == "hostrejoin") { var p = phones[0]; p.Net.Offline = true; UnityEngine.Object.Destroy(p.Root.gameObject); p.Gone = true; dropped = "host lost"; }
            }
            if (changed && !returned && frame == awayAt + 1100 && story is "hostrejoin" or "hostleaves" && frame == awayAt + 1100) { foreach (var q in phones.Skip(2)) if (!q.Gone) q.Root.gameObject.SetActive(false); shot("25-host-gone"); foreach (var q in phones) if (!q.Gone) q.Root.gameObject.SetActive(true); }
            if (changed && !returned && frame > awayAt + 2500 && story is "rejoin" or "badnet" or "hostrejoin" && changed && !returned && frame > awayAt + 2500)
            {
                var p = phones[story == "hostrejoin" ? 0 : 1]; returned = true; p.Net.Offline = false; p.Room = null;
                while (p.Room == null) { bool back = false; RoomSession.Return(p.Net, phones[story == "hostrejoin" ? 1 : 0].Room.LobbyId, (r, e) => { p.Room = r; back = true; }); Until(() => back, "return"); }
                p.Gone = false; Open(p); Frame();
            }
            foreach (var p in phones)
            {
                if (p.Gone || p.Over || p.Screen == null) continue;
                foreach (var q in p.Game.Players) if (q.Cash < 0) throw new Exception("Negative cash");
                bool card = p.Find("tap") != null, asking = p.Field<bool>("choiceOpen") && p.Room.Behind == 0;
                if (!asking || ++p.Idle < 15) continue;
                p.Idle = 0;
                var top = p.Find("dialog");
                if (rng.Next(12) == 0) { typeof(MatchScreen).GetMethod("Send", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(p.Screen, new object[] { rng.Next(2) == 0 ? QuickChat.Phrase(rng.Next(QuickChat.Count)) : QuickChat.Typed("رسالة رقم " + rng.Next(99)) }); continue; }
                var pool = World.Active(new[] { top ?? p.Find("panel") }).Where(t => t.gameObject.GetComponent<Button>() != null && t.gameObject.name != "tile").ToList();
                if (top == null && rng.Next(6) > 0) pool = pool.Take(pool.Count - 3).ToList();
                if (pool.Count > 0) pool[rng.Next(pool.Count)].gameObject.GetComponent<Button>().onClick.go();
            }
        }
        var here = phones.Where(p => !p.Gone).ToList();
        var ends = here.Select(p => p.Game.Fingerprint() + "/" + p.Game.Winner.SeatIndex + "/" + string.Join(",", p.Game.Players.Select(q => q.NetWorth()))).Distinct().ToList();
        if (ends.Count != 1) throw new Exception("The phones disagree: " + string.Join(" | ", ends));
        foreach (var p in phones) p.Root?.gameObject.SetActive(p == here.Last()); shot("26-online-winner");
        var kept = cloud.Room(phones[0].Room.Code).Data;
        Judge(here[0].Room.Plan, string.Concat(Enumerable.Range(0, RoomSession.MaxPages).Select(i => kept.TryGetValue("l" + i, out string page) ? page : "")).Split(';').Where(x => x != "").Select(MatchAction.Decode), here.Last().Game);
        Console.WriteLine($"ok online {story} {dropped}: {count} phones, phrase in {string.Join("+", saidWhere)}, {frame / 30} s, {here[0].Room.Position} decisions, {cloud.Requests} requests, {cloud.Calls} to the server, longest value {cloud.LongestValue}, most keys {cloud.MostKeys}, end {ends[0]}");
    }
}
