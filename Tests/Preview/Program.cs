// preview <repo> <out> <seed> <width>x<height> <ar|en> <opponents> <board> <minutes>
// Plays one whole match by pressing random visible buttons, and saves the first
// picture of every kind of moment. Any exception or missing glyph fails the run.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using BankAlHazz;
using BankAlHazz.UI;
using UnityEngine;
using UnityEngine.UI;

World.Repo = args[0];
string outDir = args[1]; int seed = int.Parse(args[2]);
World.Screen = new Vector2(float.Parse(args[3].Split('x')[0]), float.Parse(args[3].Split('x')[1]));
UnityEngine.Random.Rng = new System.Random(seed);
World.Advance = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, float>>>(File.ReadAllText(outDir + "/advance.json"))
    .ToDictionary(f => f.Key, f => f.Value.ToDictionary(g => (char)int.Parse(g.Key), g => g.Value));
Localization.Current = args[4] == "en" ? Language.English : Language.Arabic;
var rng = new System.Random(seed); var fate = new System.Random(seed); MatchAction.NewSeed = () => fate.Next(1, int.MaxValue); var shots = new Dictionary<string, object>(); var laidRoots = new Dictionary<Transform, float[]>();

typeof(App).GetMethod("Boot", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
App.Instance.Setup.Opponents = int.Parse(args[5]); App.Instance.Setup.BoardSize = int.Parse(args[6]); App.Instance.Setup.Minutes = int.Parse(args[7]);
for (int i = 0; i < 26; i++) World.Frame(); Shot("01-menu");
if (args.Length <= 8) { Shopping(); Dressing(); }
if (args.Length > 8 && args[8] == "poses") { OnlineRun.Poses(Shot); Save(); return; }
if (args.Length > 8 && args[8].StartsWith("training")) { Lessons(); Save(); return; }
if (args.Length > 8 && args[8] == "idle") { Idle(); Save(); return; }
if (args.Length > 8 && args[8] == "build") { BuildThenRoll(); return; }
if (args.Length > 8) { OnlineRun.Go(args[8], rng, Shot); Save(); return; }
App.Instance.ShowMatch(); World.Frame();
var match = World.Active(World.Roots).SelectMany(t => t.gameObject.parts).OfType<MatchScreen>().Single();
var game = match.GetComponent<GameManager>();
object Field(string n) => typeof(MatchScreen).GetField(n, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(match);
var boardView = (BoardView)Field("boardView"); var dialogs = (Dialogs)Field("dialogs");
Transform Find(string name) => World.Active(World.Roots).LastOrDefault(t => t.gameObject.name == name);

int barred = 0, managed = 0, driven = 0, frame = 0, clicks = 0, rollFrames = 0, coins = 0, dialogFrames = 0, idle = 0; string dialogKind = "";
for (; frame < 400000; frame++)
{
    World.Frame();
    var top = Find("dialog"); bool asking = (bool)Field("choiceOpen");
    if (Find("die") != null) { if (++rollFrames == 9) Shot("04-dice"); if (rollFrames == 38) Shot("05-dice-result"); } else rollFrames = 0;
    if (World.Active(World.Roots).Count(t => t.gameObject.name is "icon_coin" && t.parent.gameObject.name == "room") > 3) { if (++coins == 12) Shot("08-paying"); } else coins = 0;
    if (Find("world") != null && Math.Abs(Find("world").localScale.x - 2f) < .01) Shot("06-moving");
    // DRIVE=<n>: save every second picture of the first n frames on the road, to look at the movement itself.
    if (Environment.GetEnvironmentVariable("DRIVE") is string road && Find("world") != null && Find("world").localScale.x > 1.05f && Find("die") == null)
    {
        if (++driven % 2 == 0) Shot($"drive-{driven:0000}");
        if (driven >= int.Parse(road)) { Save(); return; }
    }
    // the sheet with all the news, once there is something on it
    if (frame == 2400) Call("OpenSheet"); if (frame == 2420) Shot("15-news"); if (frame == 2440) Call("CloseSheet"); if (frame == 2460 && Find("sheet-card") != null) throw new Exception("The sheet stayed open");
    // the ready phrases, and the computer's answer
    if (frame == 700) Call("OpenPhrases"); if (frame == 710) Shot("17-phrases");
    if (frame == 712) World.Active(World.Roots).Where(t => t.gameObject.name == "phrase").ElementAt(seed % QuickChat.Count).gameObject.GetComponent<Button>().onClick.go();
    // the turn clock: over the room, over a card on offer, and near its end
    if (asking && Find("turn-clock") != null && idle == 10) { Shot(top == null ? "23-clock" : "24-clock-" + dialogKind); if (game.TurnTimeRemaining < 9) Shot("25-clock-late"); }
    if (Find("turn-clock") != null && (game.TurnTimeRemaining > 30 || Find("die") != null)) throw new Exception("The turn clock is wrong");
    if (frame == 735) Shot("18-said"); if (frame == 785) Shot("19-answered");
    // a typed line, and what was said on top of the phrases
    if (frame == 1000 || frame == 3000) { TouchScreenKeyboard.Typed = "يا جماعة أنا كسبان الماتش ده من بدري، استعدوا"; Call("OpenPhrases"); World.Active(World.Roots).First(t => t.gameObject.name == "write").gameObject.GetComponent<Button>().onClick.go(); }
    if (frame == 1050 || frame == 3050) Shot("21-typed-" + frame); if (frame == 1200) Call("OpenPhrases"); if (frame == 1210) { Shot("22-log"); Call("ClosePhrases"); }
    if (Find("jail_bars") != null && World.Active(World.Roots).Any(t => t.gameObject.name == "bars") && ++barred == 40) Shot("20-behind-bars");
    foreach (var e in World.Active(World.Roots)) if (e.gameObject.name.StartsWith("mood_") && e.gameObject.GetComponent<LiveFigure>().color.a > .9f && Find("room") != null && ((CanvasGroup)Field("roomGroup")).alpha == 1) Shot("40-" + e.gameObject.name[(e.gameObject.name.LastIndexOf('_') + 1)..]);
    // the owner's view of a city that can be built on or mortgaged
    var mine = game.Players[0].Properties.LastOrDefault(q => q.IsStreet);
    if (!shots.ContainsKey("12-city-manage") && managed == 0 && frame > 6000 && asking && top == null && mine != null && (bool)Field("canManage"))
    { typeof(MatchScreen).GetMethod("OpenCity", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(match, new object[] { mine }); managed = 1; continue; }
    if (managed > 0 && top != null && ++managed == 18) Shot("12-city-manage");
    dialogFrames = top != null ? dialogFrames + 1 : 0;
    if (dialogFrames == 20) dialogKind = Kind(top);
    if (dialogFrames == 20) Shot(dialogKind);
    foreach (var p in game.Players) if (p.Cash < 0) throw new Exception($"{p.DisplayName} has {p.Cash}");
    if (dialogKind == "99-winner" && dialogFrames > 20) break;

    if (!asking && !(top != null && Kind(top) == "09-card")) { idle = 0; continue; }
    if (++idle < 24) continue; // about a second to "read"
    idle = 0;
    if (top == null) Shot(game.CurrentPlayer.InJail ? "10-jail" : "02-table");
    var pool = World.Active(new[] { top ?? Find("panel") }).Where(t => t.gameObject.GetComponent<Button>() != null && t.gameObject.name != "tile").ToList();
    // Do not let the monkey spend the match opening lists.
    if (top == null && rng.Next(6) > 0) pool = pool.Take(pool.Count - 3).ToList();
    if (pool.Count == 0) throw new Exception("Nothing to press: the match is stuck");
    pool[rng.Next(pool.Count)].gameObject.GetComponent<Button>().onClick.go(); clicks++;
}
if (frame >= 400000) throw new Exception("The match never ended");
World.Frame();
Save();
OnlineRun.Judge(match.Link.Plan, (List<MatchAction>)typeof(LocalLink).GetField("log", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(match.Link), game);
Console.WriteLine($"ok seed {seed} {string.Join(' ', args.Skip(3))}: {frame / 30} s of play, {clicks} presses, winner {game.Winner?.DisplayName}, {shots.Count} pictures");

// building leaves the camera on the board; the throw after it must not meet the clock
void BuildThenRoll()
{
    App.Instance.ShowMatch(); World.Frame();
    var screen = World.Active(World.Roots).SelectMany(t => t.gameObject.parts).OfType<MatchScreen>().Single();
    T Get<T>(string n) => (T)typeof(MatchScreen).GetField(n, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(screen);
    void Choose(string c) { typeof(MatchScreen).GetMethod("Pick", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(screen, new object[] { c }); }
    var g = screen.GetComponent<GameManager>(); var me = g.Players[0]; var town = Get<Board>("board");
    foreach (var c in town.PropertiesInGroup(PropertyGroup.Brown)) { c.Owner = me; me.Properties.Add(c); }
    bool built = false, thrown = false; int dice = 0;
    for (int f = 0; f < 20000 && dice < 20; f++)
    {
        World.Frame();
        if (Find("die") != null && Find("turn-clock") != null) throw new Exception("The clock is over the dice");
        if (thrown && Find("die") != null) dice++;
        if (Get<bool>("choiceOpen") && Get<bool>("canManage") && g.CanRoll && !thrown) { if (!built) { built = true; Choose("h1"); } else { thrown = true; if (!Get<bool>("onBoard")) throw new Exception("build: not on the board"); Choose(MatchAction.Roll); } }
        else if (Get<bool>("choiceOpen") && !thrown) Choose(MatchAction.End);
    }
    if (dice < 20) throw new Exception("build: no dice");
    Console.WriteLine("ok build: a house, then the dice");
}

// a player who never presses anything: the clock makes the safe choices, and nothing is bought or built
void Idle()
{
    App.Instance.ShowMatch(); World.Frame();
    var screen = World.Active(World.Roots).SelectMany(t => t.gameObject.parts).OfType<MatchScreen>().Single();
    var g = screen.GetComponent<GameManager>(); var me = g.Players[0]; int turns = 0, waited = 0, longest = 0; Player last = null; float before = 0;
    for (int f = 0; f < 15000 && !me.IsBankrupt && g.MatchRunning; f++)
    {
        World.Frame();
        if (g.CurrentPlayer != last) { last = g.CurrentPlayer; if (last == me) turns++; }
        waited = Find("turn-clock") == null ? 0 : g.TurnTimeRemaining > before ? 1 : waited + 1; before = g.TurnTimeRemaining; longest = Math.Max(longest, waited);
        if (waited > 0 && g.TurnTimeRemaining < 7) Shot("25-clock-late"); if (waited == 0 && shots.ContainsKey("25-clock-late")) Shot("26-time-up");
    }
    if (turns < 3 || longest < 29 * 30 || longest > 31 * 30 || me.Properties.Count > 0) throw new Exception($"idle: {turns} turns, {longest / 30f} s, {me.Properties.Count} cities");
    Console.WriteLine($"ok idle: {turns} turns went on alone, {longest / 30f} s at most each time");
}
// the training match: do what the arrow says until the end (training), or leave at one of the lessons (training1 to training3 share them)
void Lessons()
{
    string account = Profile.Mine.Encode();
    int count = new Training().Count;
    int part = args[8] == "training" ? 0 : args[8][^1] - '0';
    for (int leave = part; leave <= (part == 0 ? 0 : count); leave += 3)
    {
        App.Instance.ShowTraining(); World.Frame();
        var screen = World.Active(World.Roots).SelectMany(t => t.gameObject.parts).OfType<MatchScreen>().Single();
        T Get<T>(string n) => (T)typeof(MatchScreen).GetField(n, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(screen);
        var teacher = Get<Training>("training"); var g = screen.GetComponent<GameManager>(); var shade = World.Active(World.Roots).First(t => t.gameObject.name == "coach-layer");
        int step = 0, told = 0, wait = 0, free = 0, f = 0; bool ended = false;
        for (; f < 60000 && free < 60; f++)
        {
            World.Frame();
            if (g.CurrentPlayer == null || g.Players.Any(q => q.Cash < 0)) throw new Exception("training: money");
            if (World.Active(World.Roots).Any(t => t.gameObject.name == "turn-clock")) throw new Exception("training: a clock");
            // the houses coming down
            if (leave == 0 && teacher.Number is 6 or 7 or 8 or 16 && Get<bool>("onBoard") && !Get<bool>("choiceOpen") && Find("die") == null && Find("house_token") != null && f % 5 == 0) Shot($"raise-{f:00000}");
            var d = Find("dialog");
            if (d != null && World.Active(new[] { d }).FirstOrDefault(t => t.gameObject.name == "free") is Transform done)
            {
                if (wait++ < 24) continue; wait = 0; if (leave == 0) Shot("90-done"); ended = true; done.gameObject.GetComponent<Button>().onClick.go(); continue;
            }
            if (d != null && !Get<bool>("choiceOpen") && World.Active(new[] { d }).FirstOrDefault(t => t.gameObject.GetComponent<Button>() != null) is Transform any) { if (wait++ > 24) { wait = 0; any.gameObject.GetComponent<Button>().onClick.go(); } continue; }
            if (!Get<bool>("choiceOpen")) { wait = 0; continue; }
            if (wait++ < 14) continue;
            wait = 0;
            var now = teacher.Now;
            if (now == null)
            {
                if (free++ == 0)
                {
                    if (!Training.Groups.All(q => Get<Board>("board").PropertiesInGroup(q).All(p => p.Owner == g.Players[0]))) throw new Exception("training: a city is missing after lesson " + leave);
                    if (leave == 0) { Shot("91-free"); Find("my-cities").gameObject.GetComponent<Button>().onClick.go(); World.Frame(); Shot("92-cities"); }
                }
                var pool = World.Active(new[] { Find("dialog") ?? Find("panel") }).Where(t => t.gameObject.GetComponent<Button>() != null).ToList();
                pool[rng.Next(pool.Count)].gameObject.GetComponent<Button>().onClick.go(); continue;
            }
            if (teacher.Number != told) { told = teacher.Number; step = 0; }
            var arrow = World.Active(World.Roots).LastOrDefault(t => t.gameObject.name == "arrow");
            if (arrow == null) throw new Exception($"training: lesson {told} points at nothing");
            if (leave == 0) Shot($"{told:00}-{(char)('a' + step++)}-{now.Text}");
            if (leave == 0 && step > 6) throw new Exception("training: stuck at " + now.Text);
            if (told == leave && now.Choice != MatchAction.Bid) World.Active(new[] { shade }).First(t => t.gameObject.name == "skip").gameObject.GetComponent<Button>().onClick.go();
            else arrow.parent.gameObject.GetComponent<Button>().onClick.go();
        }
        if (free < 60) throw new Exception($"training: stopped in lesson {teacher.Number}, leaving at {leave}");
        if (leave == 0 && !ended) throw new Exception("training: no end");
    }
    if (Profile.Mine.Encode() != account) throw new Exception("training changed the account");
    Console.WriteLine($"ok training: part {part} of {count} lessons");
}
// every shelf of the store, bought and used
void Shopping()
{
    var mine = Profile.Mine;
    foreach (StoreShelf shelf in Enum.GetValues(typeof(StoreShelf)))
    {
        App.Instance.ShowStore(shelf); World.Frame(); World.Frame();
        if (shelf == StoreShelf.Cards) { mine.TakeGift(Profile.Today); mine.Pack("s"); mine.Pack("g"); App.Instance.ShowStore(shelf); World.Frame(); World.Frame(); }
        Shot("30-store-" + shelf);
        foreach (var t in World.Active(World.Roots).Where(t => t.gameObject.GetComponent<Button>() != null && t.parent.gameObject.name == "item").ToList()) if (!t.dead) { t.gameObject.GetComponent<Button>().onClick.go(); World.Frame(); }
    }
    for (int i = 0; i < 40; i++) mine.TakeGift(Profile.Today + 1 + i); // savings
    string[] tables = { "general", "alexandria", "cairo", "aswan" }, rides = { "bicycle", "scooter", "private_jet", "limousine" };
    foreach (string id in new[] { tables[seed % 4], rides[seed % 4] }) { mine.Buy(id); mine.Use(id); }
    App.Instance.ShowMenu(); World.Frame(); World.Frame(); Shot("31-menu-after");
}
// the character's clothes, for each of them
void Dressing()
{
    string[] looks = { "1512", "2321", "7403", "3630", "5472" };
    for (int i = 0; i < looks.Length; i++)
    {
        App.Instance.Setup.Avatar = i; Profile.Dress(MenuScreen.Avatars[i], looks[i]); App.Instance.ShowWardrobe();
        for (int f = 0; f < 30; f++) World.Frame();
        Shot("32-wardrobe-" + i);
        foreach (var t in World.Active(World.Roots).Where(t => t.gameObject.GetComponent<Button>() != null).ToList()) if (!t.dead && World.Active(World.Roots).Any(q => q.gameObject.name == "wardrobe") && t.parent.gameObject.name == "wardrobe" && t.gameObject.name == "ui_circle") { t.gameObject.GetComponent<Button>().onClick.go(); World.Frame(); }
        App.Instance.Setup.Avatar = i; Profile.Dress(MenuScreen.Avatars[i], looks[i]);
    }
    App.Instance.Setup.Avatar = seed % looks.Length; App.Instance.ShowMenu(); for (int f = 0; f < 30; f++) World.Frame(); Shot("33-menu-dressed");
}
void Call(string n) => typeof(MatchScreen).GetMethod(n, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(match, null);
void Save() => File.WriteAllText($"{outDir}/shots-{args[4]}-{(args.Length > 8 ? args[8] : args[5])}-{args[6]}-{args[3]}.json", JsonSerializer.Serialize(shots));

string Kind(Transform d)
{
    bool Has(string n) => World.Active(new[] { d }).Any(t => t.gameObject.name == n);
    if (Has("icon_trophy")) return "99-winner"; if (Has("hand")) return "16-hand"; if (Has("money_set")) return "11-auction"; if (Has("open-f")) return "11-opening"; if (Has("tap") || Has("court_card") || Has("community_card")) return "09-card";
    if (Has("window")) return asking() && !World.Active(new[] { d }).Any(t => t.gameObject.GetComponent<Text>()?.text.Contains(ArabicShaper.Shape(Localization.Get("owner"))) == true) ? "07-city" : "12-city-manage";
    return Has("face_banker_concept") ? "13-scores" : "14-my-cities";
    bool asking() => (bool)Field("choiceOpen");
}

// a point of a graphic lying on the table: screen place after the perspective
void Shot(string name)
{
    if (shots.ContainsKey(name)) return;
    var items = new List<object>(); var s = World.Screen;
    foreach (var r in World.Roots.Where(r => !r.dead)) Walk(r, new[] { 1f, 0, 0, 1, s.x / 2, s.y / 2 }, 1, null);
    shots[name] = items;
    void Walk(Transform t, float[] m, float alpha, float[] clip)
    {
        if (!t.gameObject.activeSelf || t.dead) return;
        if (t is RectTransform rt)
        {
            if (rt.parent is RectTransform p)
            {
                var ps = p.Size; float x = ((rt.anchorMin.x + rt.anchorMax.x) / 2 - .5f) * ps.x + rt.anchoredPosition.x, y = -(((rt.anchorMin.y + rt.anchorMax.y) / 2 - .5f) * ps.y + rt.anchoredPosition.y);
                float a = -rt.localRotation.deg * MathF.PI / 180, c = MathF.Cos(a), q = MathF.Sin(a); float[] l = { c * rt.localScale.x, q * rt.localScale.x, -q * rt.localScale.y, c * rt.localScale.y, x, y };
                m = new[] { m[0] * l[0] + m[2] * l[1], m[1] * l[0] + m[3] * l[1], m[0] * l[2] + m[2] * l[3], m[1] * l[2] + m[3] * l[3], m[0] * x + m[2] * y + m[4], m[1] * x + m[3] * y + m[5] };
            }
            var size = rt.Size; var g = t.gameObject.GetComponent<CanvasGroup>(); if (g is not null) alpha *= g.alpha;
            if (t.gameObject.GetComponent<RectMask2D>() is not null)
            {
                float w = size.x * Math.Abs(m[0]) / 2, h = size.y * Math.Abs(m[3]) / 2; var n = new[] { m[4] - w, m[5] - h, m[4] + w, m[5] + h };
                clip = clip == null ? n : new[] { Math.Max(clip[0], n[0]), Math.Max(clip[1], n[1]), Math.Min(clip[2], n[2]), Math.Min(clip[3], n[3]) };
            }
            if (t.gameObject.name is "slab" or "edge" or "face" or "flags") laidRoots[t] = m;
            var laid = t.gameObject.GetComponent<Laid>();
            if (laid is not null)
            {
                var R = laidRoots[laid.Root]; float det = R[0] * R[3] - R[1] * R[2];
                float[] To(float px, float py) // a place on the graphic, y down
                {
                    float sx = m[0] * px + m[2] * py + m[4] - R[4], sy = m[1] * px + m[3] * py + m[5] - R[5];
                    var q = TableBoard.Lay(new Vector2((R[3] * sx - R[2] * sy) / det, -(R[0] * sy - R[1] * sx) / det)) + laid.Drop;
                    return new[] { R[0] * q.x - R[2] * q.y + R[4], R[1] * q.x - R[3] * q.y + R[5] };
                }
                var li = t.gameObject.GetComponent<Image>(); var lt = t.gameObject.GetComponent<Text>();
                if (li is not null)
                {
                    const int N = 4; var vs = new List<float[]>(); var ts = new List<int>(); bool solid = li.sprite.name.StartsWith("ui_") && li.sprite.name != "ui_circle";
                    for (int r = 0; r <= N; r++) for (int k = 0; k <= N; k++) { float u = (float)k / N, v = (float)r / N; var q = To((u - .5f) * size.x, (v - .5f) * size.y); vs.Add(new[] { q[0], q[1], solid ? .3f + .4f * u : u, solid ? .3f + .4f * v : v, 1f }); }
                    for (int r = 0; r < N; r++) for (int k = 0; k < N; k++) { int o = r * (N + 1) + k; ts.AddRange(new[] { o, o + 1, o + N + 1, o + 1, o + N + 2, o + N + 1 }); }
                    items.Add(new { m = new float[] { 1, 0, 0, 1, 0, 0 }, w = size.x, h = size.y, clip, c = C(li.color, alpha), art = li.sprite.name, mesh = vs, tris = ts });
                }
                else if (lt is not null && lt.text != "")
                {
                    float[] o = To(0, 0), x1 = To(1, 0), y1 = To(0, 1);
                    items.Add(new { m = new[] { x1[0] - o[0], x1[1] - o[1], y1[0] - o[0], y1[1] - o[1], o[0], o[1] }, w = size.x, h = size.y, clip, c = C(lt.color, alpha), text = lt.text, font = lt.font.name, size = lt.fontSize, align = lt.alignment.ToString(), arc = t.gameObject.GetComponent<ArcText>()?.Radius ?? 0 });
                }
                foreach (var k in t.kids) Walk(k, m, alpha, clip);
                return;
            }
            var img = t.gameObject.GetComponent<Image>(); var txt = t.gameObject.GetComponent<Text>();
            if (img is not null && alpha > .01f) items.Add(new { m, w = size.x, h = size.y, clip, c = C(img.color, alpha), art = img.sprite?.name, slice = img.type == Image.Type.Sliced ? img.sprite.border / img.pixelsPerUnitMultiplier : 0, border = img.sprite?.border, fit = img.preserveAspect });
            var live = t.gameObject.GetComponent<LiveFigure>();
            if (live is not null && alpha * live.color.a > .01f)
            {
                var vh = new VertexHelper(); typeof(LiveFigure).GetMethod("OnPopulateMesh", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(live, new object[] { vh });
                items.Add(new { m, w = size.x, h = size.y, clip, c = C(live.color, alpha), art = t.gameObject.name, mesh = vh.verts.Select(v => new[] { v.p.x, -v.p.y, v.uv.x, 1 - v.uv.y, v.a / live.color.a }).ToList(), tris = vh.tris });
            }
            if (txt is not null && alpha > .01f && txt.text != "") items.Add(new { m, w = size.x, h = size.y, clip, c = C(txt.color, alpha), text = txt.text, font = txt.font.name, size = txt.fontSize, align = txt.alignment.ToString(), arc = t.gameObject.GetComponent<ArcText>()?.Radius ?? 0 });
        }
        foreach (var k in t.kids) Walk(k, m, alpha, clip);
    }
    static float[] C(Color c, float a) => new[] { c.r * 255, c.g * 255, c.b * 255, c.a * a };
}
