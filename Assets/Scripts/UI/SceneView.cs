using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BankAlHazz.UI
{
    /// <summary>
    /// The room: table, four chairs, the banker, scoreboard and cash drawer.
    /// Uses the approved scene picture; places on it are in its original
    /// 1920 x 1280 pixels, measured from the top left. The players sit at their
    /// chairs and the banker moves and talks. A strip of 320 on both sides widens
    /// the room, so that it fills phones of every shape.
    /// </summary>
    public class SceneView : MonoBehaviour
    {
        // opposite chairs first, so two players face each other
        private static readonly Vector2[] Chairs = { new Vector2(480, 930), new Vector2(1540, 730), new Vector2(1185, 545), new Vector2(1500, 1075) };
        // where each player's picture is cut off, and how tall it is
        private static readonly Vector2[] Seats = { new Vector2(480, 1060), new Vector2(1670, 845), new Vector2(1185, 575), new Vector2(1440, 1052) };
        private static readonly float[] Tall = { 400, 350, 300, 365 };
        private static readonly Vector2 Drawer = new Vector2(150, 690), Middle = new Vector2(960, 640), BankerHead = new Vector2(640, 95);

        private const float Side = 320, Wall = 1920 + 2 * Side;

        private RectTransform world, spot, talk;
        private Image glow, dark;
        private readonly List<Text> boardLines = new List<Text>();
        private readonly List<Image> turnMarks = new List<Image>();
        private readonly Dictionary<Player, LiveFigure> figures = new Dictionary<Player, LiveFigure>();
        private readonly Dictionary<Player, RectTransform> bars = new Dictionary<Player, RectTransform>(); // the grille of a player in jail
        private readonly HashSet<Player> jailed = new HashSet<Player>();
        private LiveFigure banker;
        private TableBoard table;
        private List<Player> players;
        private float viewWidth, viewHeight, zoom = 1;
        private Vector2 focus;
        private float clock, lit = 1, talkLeft, talkTime;
        private bool chatting; // the bubble is a phrase somebody sent

        /// <summary>Called with every feeling shown at the table.</summary>
        public Action<Player, Mood, float> Felt;

        public void Build(List<Player> seats, Board board, string theme, float width, float height, Action openScores)
        {
            players = new List<Player>(seats);
            viewWidth = width;
            viewHeight = height;
            world = Ui.Node(transform, "room", 0, 0, 1920, 1280);
            Ui.Img(world, "room_left", -960 - Side / 2 + 1, 0, Side + 2, 1280).preserveAspect = false;
            Ui.Img(world, "room_right", 960 + Side / 2 - 1, 0, Side + 2, 1280).preserveAspect = false;
            Ui.Img(world, "board_scene_concept", 0, 0, 1920, 1280);
            banker = LiveFigure.Banker(world, 1.25f);
            var hit = Ui.Img(world, "ui_tile", At(195, 445).x, At(195, 445).y, 290, 330, new Color(1, 1, 1, 0));
            Ui.Clickable(hit, openScores, false);
            // The sheet on the easel, seen a little from the side: a face and a sum for each player.
            var paper = Ui.Node(world, "paper", At(203, 452).x, At(203, 452).y, 204, 236);
            paper.localRotation = Quaternion.Euler(0, 0, 9.8f);
            Ui.Txt(paper, Localization.Get("scores"), 0, 94, 190, 40, 32, UITheme.Primary900, TextAnchor.MiddleCenter, true);
            Ui.Img(paper, "ui_pill", 0, 69, 168, 5, UITheme.Gold500);
            float row = Mathf.Min(62, 168f / players.Count), top = 58 - (168 - row * players.Count) * .25f;
            for (int i = 0; i < players.Count; i++)
            {
                float y = top - row * (i + .5f), face = row - 8;
                turnMarks.Add(Ui.Img(paper, "ui_pill", 0, y, 196, row - 2, UITheme.Gold200));
                Ui.Img(paper, "ui_circle", 66 * Ui.Dir, y, face, face, UITheme.Players[players[i].SeatIndex]);
                LiveFace.Make(paper, players[i].AvatarId, 66 * Ui.Dir, y, face - 6, players[i].Outfit);
                boardLines.Add(Ui.Txt(paper, "", -28 * Ui.Dir, y + 1, 124, row, players.Count > 2 ? 34 : 42, UITheme.Primary900, TextAnchor.MiddleCenter, true));
            }

            table = TableBoard.Make(world, board, theme);

            // Dim the room except the current player's seat, and warm the light there.
            spot = Ui.Node(world, "spot", 0, 0, 0, 0);
            dark = Ui.Img(spot, "ui_spotlight", 0, 0, 4400, 4400, new Color(.04f, .07f, .2f, .32f));
            glow = Ui.Img(spot, "ui_glow", 0, 0, 900, 900, UITheme.Gold200);
            // far chairs first, so a near player is in front
            foreach (int seat in new[] { 2, 1, 0, 3 })
            {
                var p = players.Find(q => q.SeatIndex == seat);
                if (p == null) continue;
                Vector2 c = At(Seats[seat]);
                figures[p] = LiveFigure.Bust(world, p.AvatarId, c.x, c.y, Tall[seat], 560, p.Outfit);
                var gate = Ui.Node(world, "bars", c.x, c.y + Tall[seat] * .47f, Tall[seat] * .86f, Tall[seat] * .94f);
                gate.gameObject.AddComponent<RectMask2D>();
                Ui.Img(gate, "jail_bars", 0, 0, Tall[seat] * .86f, Tall[seat] * .94f);
                gate.gameObject.SetActive(false);
                bars[p] = gate;
                Ui.Img(world, "ui_pill", c.x, c.y + 20, 236, 64, new Color(0, 0, 0, .28f));
                Ui.Img(world, "ui_pill", c.x, c.y + 26, 232, 62, UITheme.Players[seat]);
                Ui.Txt(world, p.DisplayName, c.x, c.y + 28, 204, 60, 36, seat == 3 ? UITheme.Primary900 : Color.white, TextAnchor.MiddleCenter, true);
            }
            Look(Middle, 0);
        }

        // ---- life ------------------------------------------------------------

        /// <summary>A short line in a bubble above a player, or the banker when p is null.</summary>
        private void Say(Player p, string key)
        {
            // what a person said stays long enough to be read
            if (chatting && talk != null && talkLeft > .8f) return;
            chatting = false;
            Bubble(p, Localization.Line(key), 2.1f);
        }

        /// <summary>A line that a player sent to the others.</summary>
        public void Chat(Player p, string line, float seconds)
        {
            Bubble(p, line, seconds);
            chatting = true;
        }

        private void Bubble(Player p, string line, float seconds)
        {
            if (Ui.Fast) return;
            if (talk != null) Destroy(talk.gameObject);
            float w = Mathf.Clamp(130 + line.Length * 21, 240, 560);
            Vector2 at = p == null ? BankerHead + new Vector2(w / 2 + 25, 225) : Seats[p.SeatIndex] + new Vector2(0, -Tall[p.SeatIndex] - 30);
            at.x = Mathf.Clamp(at.x, w / 2 + 20, 1900 - w / 2);
            at.y = Mathf.Max(at.y, 75);
            Vector2 c = At(at);
            // long typed lines take two rows, in smaller letters
            bool tall = line.Length > 24;
            talk = Ui.Node(world, "talk", c.x, c.y, w, 110);
            Ui.Card(talk, 0, 0, w, tall ? 116 : 100);
            float tail = p == null ? -w / 2 + 6 : Mathf.Clamp(At(Seats[p.SeatIndex]).x - c.x, -w / 2 + 50, w / 2 - 50);
            var tip = Ui.Img(talk, "ui_tile", tail, p == null ? 0 : -46, 34, 34, UITheme.Surface);
            tip.transform.localRotation = Quaternion.Euler(0, 0, 45);
            Ui.Txt(talk, line, 0, 2, w - 44, 96, tall ? 34 : 42, UITheme.Primary900, TextAnchor.MiddleCenter, true);
            talkLeft = talkTime = seconds;
            (p == null ? banker : figures[p]).Talk(1.3f);
        }

        public void StartTurn(Player p)
        {
            Spotlight(p);
            figures[p].Wave();
            Say(p, "say_turn");
            // far ahead of everybody else, and it shows
            int others = 0;
            foreach (var q in players) if (q != p && !q.IsBankrupt) others = Mathf.Max(others, q.NetWorth());
            if (p.NetWorth() > others * 1.3f && !jailed.Contains(p)) Feel(p, Mood.Proud, 3);
        }

        public void Feel(Player p, Mood mood, float seconds)
        {
            if (Ui.Fast || p.IsBankrupt && mood != Mood.Sad) return;
            figures[p].Feel(mood, seconds);
            Felt?.Invoke(p, mood, seconds);
        }

        /// <summary>The others enjoy somebody's bad luck.</summary>
        public void Gloat(Player over)
        {
            foreach (var q in players) if (q != over && !q.IsBankrupt && !jailed.Contains(q)) Feel(q, Mood.Gloat, 2.8f);
        }

        public void Happy(Player p, string key = "say_got", Mood mood = Mood.Joy) { Feel(p, mood, 2.8f); Say(p, key); }
        public void Unhappy(Player p, string key = "say_paid", Mood mood = Mood.Sad) { Sfx.Play("sad", .7f); Feel(p, mood, 3); Say(p, key); }

        /// <summary>Bars come down in front of a player, who stays sad behind them.</summary>
        public void Jail(Player p, bool inside)
        {
            if (inside == jailed.Contains(p)) return;
            if (inside) jailed.Add(p); else jailed.Remove(p);
            figures[p].Rest = inside ? Mood.Sad : Mood.None;
            if (inside) bars[p].gameObject.SetActive(true);
            var grille = (RectTransform)bars[p].GetChild(0);
            if (inside) grille.anchoredPosition = new Vector2(0, Ui.Fast ? 0 : bars[p].sizeDelta.y);
        }

        private void MoveBars()
        {
            foreach (var pair in bars)
            {
                if (!pair.Value.gameObject.activeSelf) continue;
                bool inside = jailed.Contains(pair.Key);
                var grille = (RectTransform)pair.Value.GetChild(0);
                float up = pair.Value.sizeDelta.y, y = Mathf.MoveTowards(grille.anchoredPosition.y, inside ? 0 : up, Time.deltaTime * up * 3.2f);
                grille.anchoredPosition = new Vector2(0, y);
                if (!inside && y >= up) pair.Value.gameObject.SetActive(false);
            }
        }

        public void BankerSays(string key)
        {
            banker.Nod();
            banker.Wave();
            Say(null, key);
        }

        // ---- camera and light -----------------------------------------------------

        /// <summary>The light goes off while the camera is on the banker.</summary>
        private IEnumerator Light(float to)
        {
            float from = lit;
            return Ui.Tween(.24f, Ui.InOut, k => lit = from + (to - from) * k);
        }

        private static Vector2 At(Vector2 pixel) => At(pixel.x, pixel.y);
        private static Vector2 At(float px, float py) => new Vector2(px - 960, 640 - py);

        /// <summary>Shows a picture point in the middle, never past the picture's edge.</summary>
        private void Look(Vector2 pixel, float z)
        {
            z = Mathf.Max(z, Whole);
            zoom = z;
            focus = pixel;
            Vector2 c = At(pixel) * z;
            float lx = Mathf.Max(0, (Wall * z - viewWidth) / 2), ly = Mathf.Max(0, (1280 * z - viewHeight) / 2);
            world.localScale = new Vector3(z, z, 1);
            world.anchoredPosition = new Vector2(Mathf.Clamp(-c.x, -lx, lx), Mathf.Clamp(-c.y, -ly, ly));
        }

        /// <summary>
        /// The widest view: everyone from the banker's hair to the nearest player, with
        /// the picture covering the display. A little is left over the heads and under
        /// the feet for the bars, unless the display is too square for that.
        /// </summary>
        private float Whole
        {
            get
            {
                float close = viewHeight / 1180, cover = Mathf.Max(viewWidth / Wall, viewHeight / 1280);
                return viewWidth / close < 1960 ? cover : Mathf.Max(close, cover);
            }
        }

        private IEnumerator Zoom(Vector2 pixel, float z)
        {
            Vector2 from = focus;
            float z0 = zoom;
            return Ui.Tween(.42f, Ui.InOut, k => Look(Vector2.LerpUnclamped(from, pixel, k), z0 + (z - z0) * k));
        }

        public IEnumerator Wide() { yield return Zoom(Middle, 0); yield return Light(1); }
        public IEnumerator LookAtBank() { yield return Light(0); yield return Zoom(new Vector2(620, 500), Whole * 1.42f); }

        public void Spotlight(Player p)
        {
            spot.anchoredPosition = At(Chairs[p.SeatIndex] + new Vector2(0, -60));
            for (int i = 0; i < turnMarks.Count; i++) turnMarks[i].gameObject.SetActive(players[i] == p);
        }

        public void Refresh(Func<Player, int> cash)
        {
            for (int i = 0; i < players.Count; i++)
                Ui.Set(boardLines[i], players[i].IsBankrupt ? "-" : Localization.Number(cash(players[i])));
        }

        /// <summary>Put the pieces, flags and buildings of the board on the table where they are now.</summary>
        public void RefreshTable(Func<Player, int> square) => table.Refresh(players, square);

        /// <summary>A bankrupt player fades at the table.</summary>
        public void Leave(Player p)
        {
            Feel(p, Mood.Sad, 4);
            Jail(p, false);
            figures[p].Rest = Mood.Sad;
            figures[p].color = new Color(1, 1, 1, .35f);
        }

        private void Update()
        {
            if (glow == null) return;
            clock += Time.deltaTime;
            glow.color = new Color(1f, .88f, .5f, lit * (.72f + .2f * Mathf.Sin(clock * Mathf.PI * 2 / 2.4f)));
            dark.color = new Color(.04f, .07f, .2f, lit * .32f);
            MoveBars();
            if (talk == null) return;
            talkLeft -= Time.deltaTime;
            float s = talkLeft > talkTime - .2f ? 1 - (talkLeft - talkTime + .2f) * 3 : Mathf.Clamp01(talkLeft * 7);
            talk.localScale = new Vector3(s, s, 1);
            if (talkLeft <= 0) { Destroy(talk.gameObject); talk = null; chatting = false; }
        }

        /// <summary>Coins and notes fly between a chair and the banker's drawer, or between two chairs.</summary>
        public IEnumerator Pay(Player from, Player to, int amount = 0, bool bought = false)
        {
            if (from == null) { BankerSays("bank_pays"); Feel(to, Mood.Joy, 2.8f); }
            else if (to == null)
            {
                if (!bought)
                {
                    Feel(from, Mood.Sad, 3);
                    if (amount >= 100) Gloat(from);
                }
                banker.Nod();
                banker.Wave();
            }
            // a rent: the owner enjoys it, and a big one makes the payer angry
            else { Unhappy(from, "say_paid", amount >= 200 ? Mood.Angry : Mood.Sad); Feel(to, Mood.Gloat, 3); }
            Vector2 a = At(from == null ? Drawer : Chairs[from.SeatIndex]), b = At(to == null ? Drawer : Chairs[to.SeatIndex]);
            var items = new List<RectTransform>();
            for (int i = 0; i < 7; i++) items.Add(Ui.Img(world, i % 3 == 0 ? "icon_banknotes" : "icon_coin", a.x, a.y, 90, 90).rectTransform);
            Sfx.Play("coin");
            yield return Ui.Tween(.8f, k => k, k =>
            {
                for (int i = 0; i < items.Count; i++)
                {
                    float t = Mathf.Clamp01((k * .8f - i * .045f) / .52f), e = Ui.InOut(t);
                    items[i].anchoredPosition = Vector2.LerpUnclamped(a, b, e) + new Vector2((i - 3) * 14, Mathf.Sin(e * Mathf.PI) * 260);
                    items[i].localScale = new Vector3(Mathf.Cos(e * Mathf.PI * 4), 1, 1); // two full spins
                }
            });
            foreach (var item in items) Destroy(item.gameObject);
            Sfx.Play("coin");
        }
    }
}
