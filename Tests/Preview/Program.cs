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
var rng = new System.Random(seed); var fate = new System.Random(seed); MatchAction.NewSeed = () => fate.Next(1, int.MaxValue); var shots = new Dictionary<string, object>();

typeof(App).GetMethod("Boot", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
App.Instance.Setup.Opponents = int.Parse(args[5]); App.Instance.Setup.BoardSize = int.Parse(args[6]); App.Instance.Setup.Minutes = int.Parse(args[7]);
for (int i = 0; i < 26; i++) World.Frame(); Shot("01-menu");
if (args.Length > 8 && args[8] == "poses") { OnlineRun.Poses(Shot); Save(); return; }
if (args.Length > 8) { OnlineRun.Go(args[8], rng, Shot); Save(); return; }
App.Instance.ShowMatch(); World.Frame();
var match = World.Active(World.Roots).SelectMany(t => t.gameObject.parts).OfType<MatchScreen>().Single();
var game = match.GetComponent<GameManager>();
object Field(string n) => typeof(MatchScreen).GetField(n, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(match);
var boardView = (BoardView)Field("boardView"); var dialogs = (Dialogs)Field("dialogs");
Transform Find(string name) => World.Active(World.Roots).LastOrDefault(t => t.gameObject.name == name);

int managed = 0, driven = 0, frame = 0, clicks = 0, rollFrames = 0, coins = 0, dialogFrames = 0, idle = 0; string dialogKind = "";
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
    if (top == null && rng.Next(6) > 0) pool = pool.Take(pool.Count - 2).ToList();
    if (pool.Count == 0) throw new Exception("Nothing to press: the match is stuck");
    pool[rng.Next(pool.Count)].gameObject.GetComponent<Button>().onClick.go(); clicks++;
}
if (frame >= 400000) throw new Exception("The match never ended");
World.Frame();
Save();
Console.WriteLine($"ok seed {seed} {string.Join(' ', args.Skip(3))}: {frame / 30} s of play, {clicks} presses, winner {game.Winner?.DisplayName}, {shots.Count} pictures");

void Call(string n) => typeof(MatchScreen).GetMethod(n, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(match, null);
void Save() => File.WriteAllText($"{outDir}/shots-{args[4]}-{(args.Length > 8 ? args[8] : args[5])}-{args[6]}-{args[3]}.json", JsonSerializer.Serialize(shots));

string Kind(Transform d)
{
    bool Has(string n) => World.Active(new[] { d }).Any(t => t.gameObject.name == n);
    if (Has("icon_trophy")) return "99-winner"; if (Has("money_set")) return "11-auction"; if (Has("tap") || Has("chance_card") || Has("community_card")) return "09-card";
    if (Has("window")) return asking() && !World.Active(new[] { d }).Any(t => t.gameObject.GetComponent<Text>()?.text.Contains(ArabicShaper.Shape(Localization.Get("owner"))) == true) ? "07-city" : "12-city-manage";
    return Has("face_banker_concept") ? "13-scores" : "14-my-cities";
    bool asking() => (bool)Field("choiceOpen");
}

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
            var img = t.gameObject.GetComponent<Image>(); var txt = t.gameObject.GetComponent<Text>();
            if (img is not null && alpha > .01f) items.Add(new { m, w = size.x, h = size.y, clip, c = C(img.color, alpha), art = img.sprite?.name, slice = img.type == Image.Type.Sliced ? img.sprite.border / img.pixelsPerUnitMultiplier : 0, border = img.sprite?.border, fit = img.preserveAspect });
            var live = t.gameObject.GetComponent<LiveFigure>();
            if (live is not null && alpha * live.color.a > .01f)
            {
                var vh = new VertexHelper(); typeof(LiveFigure).GetMethod("OnPopulateMesh", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(live, new object[] { vh });
                items.Add(new { m, w = size.x, h = size.y, clip, c = C(live.color, alpha), art = t.gameObject.name == "lids" ? "blink_" + t.parent.gameObject.name : t.gameObject.name, mesh = vh.verts.Select(v => new[] { v.p.x, -v.p.y, v.uv.x, 1 - v.uv.y, v.a / live.color.a }).ToList(), tris = vh.tris });
            }
            if (txt is not null && alpha > .01f && txt.text != "") items.Add(new { m, w = size.x, h = size.y, clip, c = C(txt.color, alpha), text = txt.text, font = txt.font.name, size = txt.fontSize, align = txt.alignment.ToString(), arc = t.gameObject.GetComponent<ArcText>()?.Radius ?? 0 });
        }
        foreach (var k in t.kids) Walk(k, m, alpha, clip);
    }
    static float[] C(Color c, float a) => new[] { c.r * 255, c.g * 255, c.b * 255, c.a * a };
}
