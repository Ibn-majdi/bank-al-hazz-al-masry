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
    /// 1920 x 1280 pixels, measured from the top left.
    /// </summary>
    public class SceneView : MonoBehaviour
    {
        // opposite chairs first, so two players face each other
        private static readonly Vector2[] Chairs = { new Vector2(480, 930), new Vector2(1540, 730), new Vector2(1185, 545), new Vector2(1500, 1075) };
        private static readonly Vector2 Drawer = new Vector2(150, 690), Table = new Vector2(845, 640);

        private RectTransform world, spot;
        private Image glow, dark;
        private readonly List<Text> boardLines = new List<Text>();
        private List<Player> players;
        private float viewWidth, viewHeight, zoom = 1;
        private Vector2 focus;
        private float clock, lit = 1;

        public void Build(List<Player> seats, float width, float height, Action openScores)
        {
            players = new List<Player>(seats);
            viewWidth = width;
            viewHeight = height;
            world = Ui.Node(transform, "room", 0, 0, 1920, 1280);
            Ui.Img(world, "board_scene_concept", 0, 0, 1920, 1280);
            var hit = Ui.Img(world, "ui_tile", At(195, 445).x, At(195, 445).y, 290, 330, new Color(1, 1, 1, 0));
            Ui.Clickable(hit, openScores, false);
            var paper = Ui.Node(world, "paper", At(200, 447).x, At(200, 447).y, 240, 240);
            paper.localRotation = Quaternion.Euler(0, 0, 3);
            for (int i = 0; i < players.Count; i++)
                boardLines.Add(Ui.Txt(paper, "", 0, 84 - i * 56, 226, 50, 32, Color.Lerp(UITheme.Players[players[i].SeatIndex], UITheme.Ink, .35f), TextAnchor.MiddleCenter, true));

            // Dim the room except the current player's seat, and warm the light there.
            spot = Ui.Node(world, "spot", 0, 0, 0, 0);
            dark = Ui.Img(spot, "ui_spotlight", 0, 0, 4400, 4400, new Color(.04f, .07f, .2f, .42f));
            glow = Ui.Img(spot, "ui_glow", 0, 0, 900, 900, UITheme.Gold200);
            foreach (var p in players)
            {
                Vector2 c = At(Chairs[p.SeatIndex]);
                Ui.Img(world, "ui_circle", c.x, c.y - 6, 176, 176, new Color(0, 0, 0, .25f));
                Ui.Img(world, "ui_circle", c.x, c.y, 170, 170, UITheme.Players[p.SeatIndex]);
                Ui.Img(world, "face_" + p.AvatarId, c.x, c.y, 150, 150);
            }
            Look(Table, 0);
        }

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
            z = Mathf.Max(z, viewWidth / 1920, viewHeight / 1280);
            zoom = z;
            focus = pixel;
            Vector2 c = At(pixel) * z;
            float lx = Mathf.Max(0, (1920 * z - viewWidth) / 2), ly = Mathf.Max(0, (1280 * z - viewHeight) / 2);
            world.localScale = new Vector3(z, z, 1);
            world.anchoredPosition = new Vector2(Mathf.Clamp(-c.x, -lx, lx), Mathf.Clamp(-c.y, -ly, ly));
        }

        private IEnumerator Zoom(Vector2 pixel, float z)
        {
            Vector2 from = focus;
            float z0 = zoom;
            return Ui.Tween(.42f, Ui.InOut, k => Look(Vector2.LerpUnclamped(from, pixel, k), z0 + (z - z0) * k));
        }

        public IEnumerator Wide() { yield return Zoom(Table, 0); yield return Light(1); }
        public IEnumerator LookAtBank() { yield return Light(0); yield return Zoom(new Vector2(560, 560), .95f); }

        public void Spotlight(Player p) => spot.anchoredPosition = At(Chairs[p.SeatIndex]);

        public void Refresh(Func<Player, int> cash)
        {
            for (int i = 0; i < players.Count; i++)
                Ui.Set(boardLines[i], players[i].IsBankrupt ? "-" : players[i].DisplayName.Split(' ')[0] + " " + cash(players[i]));
        }

        private void Update()
        {
            if (glow == null) return;
            clock += Time.deltaTime;
            glow.color = new Color(1f, .88f, .5f, lit * (.72f + .2f * Mathf.Sin(clock * Mathf.PI * 2 / 2.4f)));
            dark.color = new Color(.04f, .07f, .2f, lit * .42f);
        }

        /// <summary>Coins and notes fly between a chair and the banker's drawer, or between two chairs.</summary>
        public IEnumerator Pay(Player from, Player to)
        {
            Vector2 a = At(from == null ? Drawer : Chairs[from.SeatIndex]), b = At(to == null ? Drawer : Chairs[to.SeatIndex]);
            var items = new List<RectTransform>();
            for (int i = 0; i < 7; i++) items.Add(Ui.Img(world, i % 3 == 0 ? "icon_banknotes" : "icon_coin", a.x, a.y, 90, 90).rectTransform);
            Sfx.Play(Sfx.Coin);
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
            Sfx.Play(Sfx.Coin);
        }
    }
}
