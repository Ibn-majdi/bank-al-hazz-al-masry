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
        private string theme;
        private List<Player> players;
        private RectTransform world, buildings, trail, tokens, dice1, dice2;
        private Image diceImage1, diceImage2;
        private readonly Dictionary<Player, Vehicle> pawns = new Dictionary<Player, Vehicle>();
        private readonly Dictionary<Player, int> shownAt = new Dictionary<Player, int>();
        private float zoom = 1;
        private Vector2 focus;

        private float TileWidth => (Size - 2 * Corner) / (board.Size / 4 - 1);

        public void Build(Board boardToShow, List<Player> seats, string themeToShow)
        {
            theme = themeToShow;
            board = boardToShow;
            players = new List<Player>(seats);
            world = Ui.Node(transform, "world", 0, 0, Size, Size);
            Ui.Img(world, "ui_shadow", 0, -24, Size + 90, Size + 90, new Color(.05f, .1f, .25f, .5f));
            Ui.Img(world, "ui_card", 0, -16, Size + 16, Size + 16, UITheme.BoardSide(theme)); // slab side
            Surface();
            buildings = Ui.Node(world, "buildings", 0, 0, 0, 0);
            trail = Ui.Node(world, "trail", 0, 0, 0, 0);
            tokens = Ui.Node(world, "tokens", 0, 0, 0, 0);
            foreach (var p in players)
            {
                pawns[p] = Vehicle.Make(tokens, trail, p.SeatIndex, p.TokenId);
                Place(p, p.Position);
            }
            dice1 = Ui.Node(world, "die", -75, -30, 150, 150);
            dice2 = Ui.Node(world, "die", 75, -30, 150, 150);
            diceImage1 = Ui.Paint(dice1, "dice_1");
            diceImage2 = Ui.Paint(dice2, "dice_2");
            ShowDice(false);
        }

        /// <summary>Only what is printed on the board, for the one lying on the table.</summary>
        public void BuildFlat(Board boardToShow, string themeToShow)
        {
            theme = themeToShow;
            board = boardToShow;
            world = (RectTransform)transform;
            Surface();
        }

        private void Surface()
        {
            // A city theme shows its city, so the logo and the card piles make room for it.
            bool city = theme != Account.CommonTheme;
            float inside = Size - 2 * Corner, pile = city ? 158 : 210, px = city ? 262 : 210, py = city ? -258 : -190;
            Ui.Img(world, "ui_card", 0, 0, Size + 16, Size + 16, UITheme.Board(theme));
            Ui.Img(world, "theme_" + theme, 0, 0, inside, inside);
            Ui.Logo(world, 0, city ? 262 : 170, city ? 215 : 400, false);
            Ui.Img(world, "court_card", px, py, pile, pile * 1.095f).transform.localRotation = Quaternion.Euler(0, 0, -12);
            Ui.Img(world, "community_card", -px, py, pile, pile * 1.095f).transform.localRotation = Quaternion.Euler(0, 0, 12);
            for (int i = 0; i < board.Size; i++) Tile(board.GetSquare(i));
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
                string icon = sq.Type == SquareType.Go ? "icon_star" : sq.Type == SquareType.FreeParking ? "pawn_car" : sq.Type == SquareType.Jail ? "icon_jail" : "pawn_private_jet";
                bool jail = sq.Type == SquareType.Jail; // the one dark corner
                if (jail) face.color = UITheme.Primary900;
                Ui.Img(tile, icon, 0, jail ? 18 : 22, jail ? 96 : 82, jail ? 96 : 82);
                Ui.Txt(tile, label, 0, -46, w - 14, 50, jail ? 25 : 21, jail ? Color.white : UITheme.Primary900, TextAnchor.MiddleCenter, true);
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
            string art = sq.Type == SquareType.Luck ? "community_card" : sq.Type == SquareType.Court ? "court_card" : sq.Type == SquareType.Gift ? "icon_gift"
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
            standing.Clear();
            DrawOwners(buildings, (square, art, at, size) => standing[square] = (RectTransform)Ui.Img(buildings, art, at.x, at.y, size, size).transform);
        }
        private readonly Dictionary<int, RectTransform> standing = new Dictionary<int, RectTransform>(); // the last building of each square

        /// <summary>Show what was built: the new house or hotel comes down on its square.</summary>
        public IEnumerator Raise(List<int> squares)
        {
            RefreshBuildings();
            var fall = new List<KeyValuePair<RectTransform, Vector2>>();
            foreach (int i in squares)
            {
                RectTransform b;
                if (!standing.TryGetValue(i, out b)) continue;
                b.SetAsLastSibling();
                fall.Add(new KeyValuePair<RectTransform, Vector2>(b, b.anchoredPosition));
            }
            yield return Ui.Tween(.45f, k => k * k, k => Fall(fall, new Vector2(0, 130 * (1 - k)), 1 + .8f * (1 - k), 1 + .8f * (1 - k)));
            Sfx.Play("build");
            foreach (int i in squares) Light(i, UITheme.Gold500, true);
            // it squashes a little and stands up again
            yield return Ui.Tween(.3f, k => k, k => { float s = Mathf.Sin(k * Mathf.PI) * .28f; Fall(fall, new Vector2(0, -s * 14), 1 + s, 1 - s); });
        }

        private static void Fall(List<KeyValuePair<RectTransform, Vector2>> all, Vector2 off, float wide, float high)
        {
            foreach (var b in all)
            {
                if (b.Key == null) continue;
                b.Key.anchoredPosition = b.Value + off;
                b.Key.localScale = new Vector3(wide, high, 1);
            }
        }

        /// <summary>Owner flags and mortgages lie on the board; houses and hotels are put there by build(square, art, place, size).</summary>
        public void DrawOwners(Transform flat, Action<int, string, Vector2, float> build)
        {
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
                Ui.Img(flat, "ui_tile", flag.x, flag.y, upright ? len : 14, upright ? 14 : len, UITheme.Players[p.Owner.SeatIndex]);
                if (p.IsMortgaged) Ui.Img(flat, "ui_tile", c.x, c.y, upright ? len : Corner - 8, upright ? Corner - 8 : len, new Color(.2f, .25f, .35f, .45f));
                if (p.HasHotel) build(sq.Index, "hotel_token", strip + new Vector2(0, 10), Mathf.Clamp(TileWidth * .6f, 60, 76));
                for (int i = 0; i < p.Houses; i++)
                {
                    float o = (i - (p.Houses - 1) / 2f) * TileWidth * .22f;
                    build(sq.Index, "house_token", strip + new Vector2(upright ? o : 0, upright ? 0 : -o), Mathf.Clamp(TileWidth * .34f, 28, 38));
                }
            }
        }

        // ---- tokens --------------------------------------------------------

        /// <summary>The square where a player's piece is seen now; the rules may be ahead of it.</summary>
        public int ShownAt(Player p) => shownAt[p];

        private Vector2 Spot(Player p, int index)
        {
            Vector2 c = Centre(index);
            int seat = p.SeatIndex;
            return players.Count == 1 ? c : c + new Vector2(seat % 2 == 0 ? -17 : 17, seat < 2 ? -8 : 20);
        }

        private RectTransform Pawn(Player p) => (RectTransform)pawns[p].transform;

        public void Place(Player p, int index)
        {
            shownAt[p] = index;
            Pawn(p).anchoredPosition = Spot(p, index);
        }

        public void Remove(Player p) => pawns[p].gameObject.SetActive(false);

        /// <summary>
        /// Drive along the edge of the board: speed up, round the corners, brake on
        /// the last square. Every square lights up as the vehicle passes it.
        /// </summary>
        public IEnumerator Walk(Player p, int to, bool backwards)
        {
            var pawn = Pawn(p);
            var vehicle = pawns[p];
            pawn.SetAsLastSibling();
            var stops = new List<Vector2> { pawn.anchoredPosition };
            var squares = new List<int> { shownAt[p] };
            while (squares[squares.Count - 1] != to)
            {
                squares.Add((squares[squares.Count - 1] + (backwards ? board.Size - 1 : 1)) % board.Size);
                stops.Add(Spot(p, squares[squares.Count - 1]));
            }
            int n = stops.Count - 1;
            if (n == 0) yield break;
            var reach = new float[n + 1]; // distance from the start to each square
            for (int i = 1; i <= n; i++) reach[i] = reach[i - 1] + Length(stops[i] - stops[i - 1]);
            float length = reach[n];

            Vector2 first = (stops[1] - stops[0]) * (backwards ? -1 : 1);
            yield return vehicle.SetOff(first.x > 1 || first.x > -1 && first.y < 0);
            // Long card trips go faster, so they never feel slow.
            float seconds = .5f + .19f * Mathf.Min(n, 12) + .05f * Mathf.Max(0, n - 12);
            float gain = Mathf.Min(.3f, .45f / seconds), brake = Mathf.Min(.4f, .6f / seconds), top = 1 / (1 - gain / 2 - brake / 2);
            int passed = 0;
            yield return Ui.Tween(seconds, k => k, k =>
            {
                float speed = k < gain ? k / gain : k > 1 - brake ? (1 - k) / brake : 1, push = k < gain ? 1 : k > 1 - brake ? -1 : 0;
                float done = k < gain ? k * k / gain / 2 : k > 1 - brake ? 1 / top - (1 - k) * (1 - k) / brake / 2 : k - gain / 2;
                float at = k >= 1 ? length : done * top * length;
                // Averaging a little before and after turns the corners into curves.
                float round = Mathf.Min(38, Mathf.Min(at, length - at));
                Vector2 back = Along(stops, reach, at - round), front = Along(stops, reach, at + round);
                pawn.anchoredPosition = (back + front) * .5f;
                Vector2 ahead = Along(stops, reach, Mathf.Min(length, at + 40)) - Along(stops, reach, Mathf.Max(0, at - 40));
                vehicle.Drive(ahead * ((backwards ? -1 : 1) / Mathf.Max(1, Length(ahead))), speed, push, backwards);
                Look(pawn.anchoredPosition, zoom);
                while (passed < n && at >= reach[passed + 1] - 1)
                {
                    passed++;
                    shownAt[p] = squares[passed];
                    Light(squares[passed], UITheme.Players[p.SeatIndex], passed == n);
                    // a small scale that climbs towards the last square
                    Sfx.Play("tick", passed == n ? .8f : .4f, .8f + .5f * Mathf.Min(passed, 12) / 12f);
                }
            });
            yield return vehicle.Park();
        }

        private static float Length(Vector2 v) => Mathf.Sqrt(v.x * v.x + v.y * v.y);

        private static Vector2 Along(List<Vector2> stops, float[] reach, float at)
        {
            int i = 1;
            while (i < stops.Count - 1 && at > reach[i]) i++;
            return Vector2.LerpUnclamped(stops[i - 1], stops[i], Mathf.Clamp01((at - reach[i - 1]) / Mathf.Max(1, reach[i] - reach[i - 1])));
        }

        private void Light(int index, Color c, bool last)
        {
            if (Ui.Fast) return;
            int side = board.Size / 4;
            bool corner = index % side == 0, upright = index / side % 2 == 0;
            Vector2 size = new Vector2(corner || !upright ? Corner - 4 : TileWidth - 4, corner || upright ? Corner - 4 : TileWidth - 4);
            Fading.Make(trail, "ui_tile", Centre(index), size, new Color(c.r, c.g, c.b, last ? .8f : .5f), last ? 1.1f : .55f, last ? 1.12f : 1, Vector2.zero);
        }

        /// <summary>Lifted off the board and dropped somewhere else: on the way to jail.</summary>
        public IEnumerator Jump(Player p, int to)
        {
            var pawn = Pawn(p);
            pawn.SetAsLastSibling();
            Vector2 a = pawn.anchoredPosition, b = Spot(p, to);
            yield return Ui.Tween(.7f, Ui.InOut, k =>
            {
                pawn.anchoredPosition = Vector2.LerpUnclamped(a, b, k) + new Vector2(0, Mathf.Sin(k * Mathf.PI) * 120);
                pawn.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(k * Mathf.PI * 2) * 14);
                Look(pawn.anchoredPosition, zoom);
            });
            pawn.localRotation = Quaternion.Euler(0, 0, 0);
            shownAt[p] = to;
            Light(to, UITheme.Danger, true);
            Sfx.Play("jail");
        }

        // ---- camera --------------------------------------------------------

        private void Look(Vector2 at, float z)
        {
            zoom = z;
            focus = at;
            // Close up, the camera may look a little past the edge, so the vehicle is not squeezed into it.
            float limit = Mathf.Max(0, (Size * z - Size) / 2 + (z - 1) * 210);
            world.localScale = new Vector3(z, z, 1);
            world.anchoredPosition = new Vector2(Mathf.Clamp(-at.x * z, -limit, limit), Mathf.Clamp(-at.y * z, -limit, limit));
        }

        public IEnumerator Zoom(Vector2 at, float z)
        {
            Vector2 from = focus;
            float z0 = zoom;
            yield return Ui.Tween(.42f, Ui.InOut, k => Look(Vector2.LerpUnclamped(from, at, k), z0 + (z - z0) * k));
        }

        public IEnumerator ZoomTo(Player p, float z) => Zoom(Pawn(p).anchoredPosition, z);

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
            Sfx.Play("dice");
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
