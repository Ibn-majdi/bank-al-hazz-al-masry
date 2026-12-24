using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BankAlHazz.UI
{
    /// <summary>
    /// The board as it lies on the table of the room: the same printed board, laid
    /// down in the picture's perspective, with the pieces and houses standing on it.
    /// </summary>
    public class TableBoard : MonoBehaviour
    {
        private const float Half = BoardView.Size / 2 + 8;
        // The four corners of the board on the room picture (1920 x 1280 from its top left).
        // The table pictures of Tools/make_table.py keep their patterns outside it.
        private static readonly Vector2 Near = Place(1049, 998), Right = Place(1554, 787), Far = Place(1102, 615), Left = Place(583, 763);
        private static Vector2 Place(float x, float y) => new Vector2(x - 960, 640 - y);

        private BoardView view;
        private RectTransform flags, pieces;
        private Board board;
        private string shown;

        // the perspective: x and y on the board (0 to 1) to a place in the room
        private static readonly float g, h, a, b, d, e;

        static TableBoard()
        {
            Vector2 s = Near - Right + Far - Left, p = Right - Far, q = Left - Far;
            float under = p.x * q.y - q.x * p.y;
            g = (s.x * q.y - q.x * s.y) / under;
            h = (p.x * s.y - s.x * p.y) / under;
            a = Right.x - Near.x + g * Right.x; b = Left.x - Near.x + h * Left.x;
            d = Right.y - Near.y + g * Right.y; e = Left.y - Near.y + h * Left.y;
        }

        /// <summary>From a place on the flat board to a place in the room.</summary>
        public static Vector2 Lay(Vector2 p)
        {
            float x = (p.x + Half) / (2 * Half), y = (p.y + Half) / (2 * Half), w = g * x + h * y + 1;
            return new Vector2((a * x + b * y + Near.x) / w, (d * x + e * y + Near.y) / w);
        }

        public static TableBoard Make(Transform room, Board board, string theme)
        {
            var root = Ui.Node(room, "table", 0, 0, 0, 0);
            var t = root.gameObject.AddComponent<TableBoard>();
            t.board = board;
            Vector2 c = Place(1075, 845);
            Ui.Img(root, "table_" + theme, c.x, c.y, 1220, 560);
            // a slab with a shadow under it
            var slab = Ui.Node(root, "slab", 0, 0, 0, 0);
            Ui.Img(slab, "ui_card", 0, 0, 2 * Half + 26, 2 * Half + 26, new Color(0, 0, .05f, .3f));
            Bend(slab, slab, new Vector2(3, -17));
            var edge = Ui.Node(root, "edge", 0, 0, 0, 0);
            Ui.Img(edge, "ui_card", 0, 0, 2 * Half, 2 * Half, UITheme.BoardSide(theme));
            Bend(edge, edge, new Vector2(0, -11));
            var face = Ui.Node(root, "face", 0, 0, 0, 0);
            t.view = face.gameObject.AddComponent<BoardView>();
            t.view.BuildFlat(board, theme);
            Bend(face, face, Vector2.zero);
            t.flags = Ui.Node(root, "flags", 0, 0, 0, 0);
            t.pieces = Ui.Node(root, "pieces", 0, 0, 0, 0);
            return t;
        }

        private static void Bend(Transform root, Transform part, Vector2 drop)
        {
            var graphic = part.gameObject.GetComponent<Graphic>();
            if (graphic != null)
            {
                graphic.raycastTarget = false;
                var bend = part.gameObject.AddComponent<Laid>();
                bend.Root = root;
                bend.Drop = drop;
            }
            for (int i = 0; i < part.childCount; i++) Bend(root, part.GetChild(i), drop);
        }

        /// <summary>Draw owners, buildings and pieces again if anything changed.</summary>
        public void Refresh(List<Player> players, Func<Player, int> square)
        {
            string now = "";
            foreach (var p in players) now += p.IsBankrupt ? "-," : square(p) + ",";
            foreach (var sq in board.Squares)
                if (sq.Property != null && sq.Property.Owner != null)
                    now += sq.Index + ":" + sq.Property.Owner.SeatIndex + sq.Property.Houses + (sq.Property.HasHotel ? "t" : "") + (sq.Property.IsMortgaged ? "m" : "") + ",";
            if (now == shown) return;
            shown = now;
            // The old ones stay until the end of the frame, so new ones go on nodes of their own.
            var parent = flags.parent;
            Destroy(flags.gameObject);
            Destroy(pieces.gameObject);
            flags = Ui.Node(parent, "flags", 0, 0, 0, 0);
            pieces = Ui.Node(parent, "pieces", 0, 0, 0, 0);

            var standing = new List<KeyValuePair<float, Action>>();
            view.DrawOwners(flags, (index, art, at, size) =>
            {
                Vector2 c = Lay(at);
                standing.Add(new KeyValuePair<float, Action>(c.y, () => Ui.Img(pieces, art, c.x, c.y + size * .3f, size * .95f, size * .95f)));
            });
            Bend(flags, flags, Vector2.zero);
            foreach (var p in players)
            {
                if (p.IsBankrupt) continue;
                var who = p;
                Vector2 c = Lay(view.Centre(square(p)) + new Vector2(p.SeatIndex % 2 == 0 ? -30 : 30, p.SeatIndex < 2 ? -30 : 30));
                standing.Add(new KeyValuePair<float, Action>(c.y, () =>
                {
                    Ui.Img(pieces, "ui_glow", c.x, c.y - 4, 104, 50, new Color(0, 0, .08f, .8f));
                    Ui.Img(pieces, "ui_circle", c.x, c.y, 66, 34, Color.white);
                    Ui.Img(pieces, "ui_circle", c.x, c.y, 58, 28, UITheme.Players[who.SeatIndex]);
                    Ui.Img(pieces, "pawn_" + who.TokenId, c.x, c.y + 32, 82, 82);
                }));
            }
            standing.Sort((m, n) => n.Key.CompareTo(m.Key)); // the far ones first
            foreach (var s in standing) s.Value();
        }
    }

    /// <summary>Moves every corner of a picture or letter to where it lies on the table.</summary>
    public class Laid : BaseMeshEffect
    {
        public Transform Root;
        public Vector2 Drop;

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || Root == null) return;
            if (vh.currentVertCount == 4 && GetComponent<Image>() != null) Split(vh);
            UIVertex v = default(UIVertex);
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref v, i);
                Vector3 p = Root.InverseTransformPoint(transform.TransformPoint(v.position));
                Vector2 to = TableBoard.Lay(new Vector2(p.x, p.y)) + Drop;
                v.position = transform.InverseTransformPoint(Root.TransformPoint(new Vector3(to.x, to.y, 0)));
                vh.SetUIVertex(v, i);
            }
        }

        /// <summary>Cut a plain picture into small squares: two large triangles would show a fold in it.</summary>
        private static void Split(VertexHelper vh)
        {
            const int n = 4;
            var corner = new UIVertex[4]; // bottom left, top left, top right, bottom right
            for (int i = 0; i < 4; i++) vh.PopulateUIVertex(ref corner[i], i);
            vh.Clear();
            for (int r = 0; r <= n; r++)
                for (int c = 0; c <= n; c++)
                {
                    float x = (float)c / n, y = (float)r / n;
                    UIVertex v = corner[0];
                    v.position = Vector3.Lerp(Vector3.Lerp(corner[0].position, corner[3].position, x), Vector3.Lerp(corner[1].position, corner[2].position, x), y);
                    v.uv0 = Vector4.Lerp(Vector4.Lerp(corner[0].uv0, corner[3].uv0, x), Vector4.Lerp(corner[1].uv0, corner[2].uv0, x), y);
                    vh.AddVert(v);
                }
            for (int r = 0; r < n; r++)
                for (int c = 0; c < n; c++)
                {
                    int o = r * (n + 1) + c;
                    vh.AddTriangle(o, o + n + 1, o + n + 2);
                    vh.AddTriangle(o + n + 2, o + 1, o);
                }
        }
    }
}
