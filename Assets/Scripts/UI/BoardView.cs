using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BankAlHazz.UI
{
    /// <summary>The square board seen from above: tiles, owners, buildings, tokens and dice.</summary>
    public class BoardView : MonoBehaviour
    {
        public const float Size = 1040, Corner = 150;
        public Action<BoardSquare> OnTile;

        private Board board;
        private List<Player> players;
        private RectTransform world, buildings, tokens, dice1, dice2;
        private Image diceImage1, diceImage2;
        private readonly Dictionary<Player, RectTransform> pawns = new Dictionary<Player, RectTransform>();
        private readonly Dictionary<Player, int> shownAt = new Dictionary<Player, int>();
        private float zoom = 1;
        private Vector2 focus;

        private float TileWidth => (Size - 2 * Corner) / (board.Size / 4 - 1);

        public void Build(Board boardToShow, List<Player> seats)
        {
            board = boardToShow;
            players = new List<Player>(seats);
            world = Ui.Node(transform, "world", 0, 0, Size, Size);
            Ui.Img(world, "ui_shadow", 0, -24, Size + 90, Size + 90, new Color(.05f, .1f, .25f, .5f));
            Ui.Img(world, "ui_card", 0, -16, Size + 16, Size + 16, UITheme.Primary900); // slab side
            Ui.Img(world, "ui_card", 0, 0, Size + 16, Size + 16, UITheme.Primary600);
            Ui.Img(world, "ui_tile", 0, 0, Size - 2 * Corner, Size - 2 * Corner, UITheme.Primary50);
            Ui.Img(world, "game_logo", 0, 170, 400, 330);
            Ui.Txt(world, Localization.Get("app_name"), 0, 104, 300, 60, Ui.Dir > 0 ? 34 : 24, Color.white, TextAnchor.MiddleCenter, true);
            Ui.Img(world, "chance_card", 210, -190, 210, 230).transform.localRotation = Quaternion.Euler(0, 0, -12);
            Ui.Img(world, "community_card", -210, -190, 210, 230).transform.localRotation = Quaternion.Euler(0, 0, 12);
            for (int i = 0; i < board.Size; i++) Tile(board.GetSquare(i));
            buildings = Ui.Node(world, "buildings", 0, 0, 0, 0);
            tokens = Ui.Node(world, "tokens", 0, 0, 0, 0);
            string[] vehicles = { "pawn_bicycle", "pawn_scooter", "pawn_tuktuk", "pawn_car" };
            foreach (var p in players)
            {
                var pawn = Ui.Node(tokens, "pawn", 0, 0, 64, 64);
                Ui.Img(pawn, "ui_circle", 0, -18, 58, 30, new Color(0, 0, 0, .3f));
                Ui.Img(pawn, "ui_circle", 0, -14, 58, 32, UITheme.Players[p.SeatIndex]);
                Ui.Img(pawn, vehicles[p.SeatIndex], 0, 14, 72, 72);
                pawns[p] = pawn;
                Place(p, p.Position);
            }
            dice1 = Ui.Node(world, "die", -75, -30, 150, 150);
            dice2 = Ui.Node(world, "die", 75, -30, 150, 150);
            diceImage1 = Ui.Paint(dice1, "dice_1");
            diceImage2 = Ui.Paint(dice2, "dice_2");
            ShowDice(false);
        }

        /// <summary>Square 0 is the bottom-right corner; play runs clockwise.</summary>
        public Vector2 Centre(int index)
        {
            int side = board.Size / 4, edge = index / side, step = index % side;
            float outer = Size / 2 - Corner / 2;
            float along = step == 0 ? outer : Size / 2 - Corner - TileWidth * (step - .5f);
            switch (edge)
            {
                case 0: return new Vector2(along, -outer);
                case 1: return new Vector2(-outer, -along);
                case 2: return new Vector2(-along, outer);
                default: return new Vector2(outer, along);
            }
        }

        private void Tile(BoardSquare sq)
        {
            int side = board.Size / 4, edge = sq.Index / side;
            bool corner = sq.Index % side == 0, upright = edge % 2 == 0;
            Vector2 c = Centre(sq.Index);
            float w = corner || !upright ? Corner : TileWidth, h = corner || upright ? Corner : TileWidth;
            var tile = Ui.Node(world, "tile", c.x, c.y, w, h);
            var face = Ui.Img(tile, "ui_tile", 0, 0, w - 4, h - 4, corner ? UITheme.Gold200 : UITheme.Surface);
            Ui.Clickable(face, () => { if (OnTile != null) OnTile(sq); }, false);

            string label = sq.Property != null ? Localization.Pick(sq.Property.NameAr, sq.Property.NameEn) : Localization.Pick(sq.NameAr, sq.NameEn);
            if (corner)
            {
                string icon = sq.Type == SquareType.Go ? "icon_star" : sq.Type == SquareType.FreeParking ? "pawn_car" : "icon_key";
                Ui.Img(tile, icon, 0, 22, 82, 82);
                Ui.Txt(tile, label, 0, -44, w - 14, 50, 21, UITheme.Primary900, TextAnchor.MiddleCenter, true);
                return;
            }

            // Colour strip on the side facing the middle of the board.
            Vector2 inward = edge == 0 ? Vector2.up : edge == 1 ? Vector2.right : edge == 2 ? Vector2.down : Vector2.left;
            const float strip = 32;
            Vector2 textShift = Vector2.zero;
            float textWidth = w - 6;
            if (sq.Property != null)
            {
                Ui.Img(tile, "ui_tile", inward.x * (w / 2 - strip / 2 - 2), inward.y * (h / 2 - strip / 2 - 2),
                    upright ? w - 4 : strip, upright ? strip : h - 4, UITheme.Group(sq.Property.Group));
                textShift = inward * (-strip / 2);
                if (!upright) textWidth -= strip;
            }
            string art = sq.Type == SquareType.Chance ? "chance_card" : sq.Type == SquareType.CommunityChest ? "community_card"
                : sq.Type == SquareType.IncomeTax || sq.Type == SquareType.LuxuryTax ? "icon_banknotes"
                : sq.Type == SquareType.Transport ? "icon_map_pin" : sq.Type == SquareType.Utility ? "icon_energy" : null;
            float size = Mathf.Clamp(TileWidth * .21f, 16, 23);
            if (art == null)
            {
                Ui.Txt(tile, label, textShift.x, textShift.y + (edge == 0 ? 20 : upright ? 14 : 12), textWidth, h, size, UITheme.Ink, TextAnchor.MiddleCenter, true);
                Ui.Txt(tile, sq.Property.Price.ToString(), textShift.x, textShift.y - (edge == 0 ? 32 : upright ? 42 : 25), textWidth, 24, size + 2, UITheme.Primary600, TextAnchor.MiddleCenter, true);
            }
            else if (upright)
            {
                Ui.Img(tile, art, 0, textShift.y + 24, TileWidth * .62f, 56);
                Ui.Txt(tile, label, 0, textShift.y - 32, textWidth, 50, size - 1, UITheme.Ink, TextAnchor.MiddleCenter, true);
            }
            else
            {
                Ui.Img(tile, art, textShift.x + textWidth * .32f, 0, 44, 56);
                Ui.Txt(tile, label, textShift.x - textWidth * .17f, 0, textWidth * .62f, h, size - 1, UITheme.Ink, TextAnchor.MiddleCenter, true);
            }
        }

        /// <summary>Redraw owner flags, houses, hotels and mortgages.</summary>
        public void RefreshBuildings()
        {
            Ui.Clear(buildings);
            int side = board.Size / 4;
            foreach (var sq in board.Squares)
            {
                var p = sq.Property;
                if (p == null || p.Owner == null) continue;
                int edge = sq.Index / side;
                bool upright = edge % 2 == 0;
                Vector2 c = Centre(sq.Index), inward = edge == 0 ? Vector2.up : edge == 1 ? Vector2.right : edge == 2 ? Vector2.down : Vector2.left;
                Vector2 flag = c - inward * (Corner / 2 - 8), strip = c + inward * (Corner / 2 - 18);
                float len = TileWidth - 10;
                Ui.Img(buildings, "ui_tile", flag.x, flag.y, upright ? len : 14, upright ? 14 : len, UITheme.Players[p.Owner.SeatIndex]);
                if (p.IsMortgaged) Ui.Img(buildings, "ui_tile", c.x, c.y, upright ? len : Corner - 8, upright ? Corner - 8 : len, new Color(.2f, .25f, .35f, .45f));
                if (p.HasHotel) Ui.Img(buildings, "hotel_token", strip.x, strip.y + 10, 60, 60);
                for (int i = 0; i < p.Houses; i++)
                {
                    float o = (i - (p.Houses - 1) / 2f) * 18;
                    Ui.Img(buildings, "house_token", strip.x + (upright ? o : 0), strip.y + (upright ? 0 : -o), 28, 28);
                }
            }
        }

        // ---- tokens --------------------------------------------------------

        private Vector2 Spot(Player p, int index)
        {
            Vector2 c = Centre(index);
            int seat = p.SeatIndex;
            return players.Count == 1 ? c : c + new Vector2(seat % 2 == 0 ? -17 : 17, seat < 2 ? -8 : 20);
        }

        public void Place(Player p, int index)
        {
            shownAt[p] = index;
            pawns[p].anchoredPosition = Spot(p, index);
        }

        public void Remove(Player p) => pawns[p].gameObject.SetActive(false);

        public IEnumerator Walk(Player p, int to, bool backwards)
        {
            var pawn = pawns[p];
            pawn.SetAsLastSibling();
            int step = backwards ? board.Size - 1 : 1;
            int distance = ((backwards ? shownAt[p] - to : to - shownAt[p]) + board.Size) % board.Size;
            // Long card trips run faster, so they never feel slow.
            float hop = distance > 12 ? .09f : .18f, rest = distance > 12 ? .01f : .06f;
            while (shownAt[p] != to)
            {
                Vector2 a = pawn.anchoredPosition;
                int next = (shownAt[p] + step) % board.Size;
                Vector2 b = Spot(p, next);
                yield return Ui.Tween(hop, Ui.OutQuad, k =>
                {
                    pawn.anchoredPosition = Vector2.LerpUnclamped(a, b, k) + new Vector2(0, Mathf.Sin(k * Mathf.PI) * 40);
                    Look(pawn.anchoredPosition, zoom);
                });
                shownAt[p] = next;
                Sfx.Play(Sfx.Hop);
                yield return Ui.Wait(rest);
            }
        }

        public IEnumerator Jump(Player p, int to)
        {
            var pawn = pawns[p];
            Vector2 a = pawn.anchoredPosition, b = Spot(p, to);
            yield return Ui.Tween(.6f, Ui.InOut, k =>
            {
                pawn.anchoredPosition = Vector2.LerpUnclamped(a, b, k) + new Vector2(0, Mathf.Sin(k * Mathf.PI) * 120);
                Look(pawn.anchoredPosition, zoom);
            });
            shownAt[p] = to;
        }

        // ---- camera --------------------------------------------------------

        private void Look(Vector2 at, float z)
        {
            zoom = z;
            focus = at;
            float limit = Mathf.Max(0, (Size * z - Size) / 2);
            world.localScale = new Vector3(z, z, 1);
            world.anchoredPosition = new Vector2(Mathf.Clamp(-at.x * z, -limit, limit), Mathf.Clamp(-at.y * z, -limit, limit));
        }

        public IEnumerator Zoom(Vector2 at, float z)
        {
            Vector2 from = focus;
            float z0 = zoom;
            yield return Ui.Tween(.42f, Ui.InOut, k => Look(Vector2.LerpUnclamped(from, at, k), z0 + (z - z0) * k));
        }

        public IEnumerator ZoomTo(Player p, float z) => Zoom(pawns[p].anchoredPosition, z);

        // ---- dice ----------------------------------------------------------

        public void ShowDice(bool on)
        {
            dice1.gameObject.SetActive(on);
            dice2.gameObject.SetActive(on);
        }

        public IEnumerator RollDice(int a, int b)
        {
            ShowDice(true);
            dice1.SetAsLastSibling();
            dice2.SetAsLastSibling();
            Sfx.Play(Sfx.Dice);
            Vector2 end1 = new Vector2(-85, -20), end2 = new Vector2(85, -50), start = new Vector2(330, -330);
            yield return Ui.Tween(.9f, k => k, k =>
            {
                float run = Ui.OutCubic(k), bounce = Mathf.Abs(Mathf.Sin(k * Mathf.PI * 3)) * (1 - k) * 190;
                dice1.anchoredPosition = Vector2.LerpUnclamped(start, end1, run) + new Vector2(0, bounce);
                dice2.anchoredPosition = Vector2.LerpUnclamped(start + new Vector2(60, 90), end2, run) + new Vector2(0, bounce * .8f);
                diceImage1.sprite = Ui.Art("dice_roll_" + (int)(run * 22) % 12);
                diceImage2.sprite = Ui.Art("dice_roll_" + ((int)(run * 25) + 5) % 12);
            });
            diceImage1.sprite = Ui.Art("dice_" + a);
            diceImage2.sprite = Ui.Art("dice_" + b);
            yield return Ui.Tween(.26f, Ui.OutBack, k => dice1.localScale = dice2.localScale = new Vector3(1.25f - .25f * k, 1.25f - .25f * k, 1));
            yield return Ui.Wait(.45f);
        }
    }
}
