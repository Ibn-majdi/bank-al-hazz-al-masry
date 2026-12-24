using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BankAlHazz.UI
{
    /// <summary>
    /// Brings a flat character picture to life. The picture is drawn on a fine
    /// grid and the grid is bent every frame: breathing, head turns, hair, a
    /// waving arm, hops and sadness. Eyelids are a second small picture on the
    /// same bent grid (Tools/make_blinks.py), and so are the expressions
    /// (Tools/make_moods.py) and coloured clothes (Tools/make_wardrobe.py). No extra art or 3D model needed.
    /// Rig numbers are pixels of the sprite, measured from its top left.
    /// </summary>
    public class LiveFigure : MaskableGraphic
    {
        private class Rig
        {
            public float Width, Height;
            public Vector2 Neck, Elbow, Hair;
            public Rect Arm;             // the forearm and hand
            public bool ArmIsLevel;      // reaches sideways instead of up
            public float HairRadius, WaveDegrees;
            public Rect Eyes;
            public Rect Face;            // the box of the expressions and the glasses
            public Vector2 Jaw;          // middle of the lower lip
            public float JawReach;
            public float SeamX, SeamY;   // an empty column between the hand and the hair, down to SeamY
            public Vector2 Head;         // only for a character painted into a scene:
            public float HeadRadius;     // movement fades out around the head
        }

        private static Rect Box(float x0, float y0, float x1, float y1) => new Rect(x0, y0, x1 - x0, y1 - y0);

        private static Rig RigOf(string art)
        {
            switch (art)
            {
                case "avatar_01_businessman": return new Rig { Width = 391, Height = 1024, Neck = new Vector2(215, 250), Elbow = new Vector2(62, 445), Arm = Box(0, 280, 104, 440), WaveDegrees = 7, Eyes = Box(111, 104, 235, 167), Face = Box(104, 78, 258, 226), Jaw = new Vector2(180, 212), JawReach = 50 };
                case "avatar_02_businesswoman": return new Rig { Width = 494, Height = 1024, Neck = new Vector2(262, 235), Elbow = new Vector2(170, 400), Arm = Box(0, 365, 165, 515), ArmIsLevel = true, Hair = new Vector2(80, 330), HairRadius = 150, WaveDegrees = 9, Eyes = Box(183, 102, 309, 162), Face = Box(176, 82, 312, 216), Jaw = new Vector2(255, 200), JawReach = 44 };
                case "avatar_03_alexandrian": return new Rig { Width = 387, Height = 1024, Neck = new Vector2(230, 270), Elbow = new Vector2(55, 440), Arm = Box(0, 235, 96, 440), WaveDegrees = 9, Eyes = Box(113, 117, 247, 188), Face = Box(104, 88, 278, 250), Jaw = new Vector2(207, 236), JawReach = 56 };
                case "avatar_04_student": return new Rig { Width = 445, Height = 1024, Neck = new Vector2(245, 285), Elbow = new Vector2(62, 395), Arm = Box(0, 155, 122, 395), SeamX = 118, SeamY = 292, Hair = new Vector2(350, 130), HairRadius = 150, WaveDegrees = 15, Eyes = Box(154, 158, 280, 221), Face = Box(146, 138, 300, 280), Jaw = new Vector2(222, 262), JawReach = 50 };
                case "avatar_05_cairene": return new Rig { Width = 419, Height = 1024, Neck = new Vector2(258, 255), Elbow = new Vector2(92, 400), Arm = Box(0, 155, 116, 400), SeamX = 103, SeamY = 286, WaveDegrees = 13, Eyes = Box(222, 96, 327, 138), Face = Box(196, 58, 346, 200), Jaw = new Vector2(262, 185), JawReach = 38 };
                default: return new Rig { Width = 1536, Height = 1024, Neck = new Vector2(450, 320), Elbow = new Vector2(560, 545), Hair = new Vector2(522, 478), Eyes = Box(386, 190, 506, 245), Jaw = new Vector2(462, 288), JawReach = 48, Head = new Vector2(405, 200), HeadRadius = 185 };
            }
        }

        private static readonly System.Random Chance = new System.Random();

        private Sprite art;
        private Rig rig;
        private Rect covers, drawn;    // what the sprite shows, and the part of it to draw
        private LiveFigure body;       // set on the eyelids: they follow this figure
        private LiveFigure lids, look;                      // eyelids, and the expression under them
        private readonly List<LiveFigure> worn = new List<LiveFigure>();
        private bool twin;             // same grid as the body
        private Vector2[] bent;        // where the grid is now, shared with the clothes
        private bool stale = true;
        private float scale, fade;
        private int columns, rows;

        // current pose
        private float clock, headAngle, armAngle, breath, hair, lift, squash = 1, lidsAt;
        private float nextBlink, blinkStart = -1, happy, wave, nod, talk, jaw;
        private Mood mood, shownMood;
        private float moodLeft, moodShown;

        /// <summary>The expression to go back to when nothing special happens.</summary>
        public Mood Rest;

        public override Texture mainTexture => art != null ? art.texture : base.mainTexture;

        /// <summary>A character from the head down to a cut line, standing on y.</summary>
        public static LiveFigure Bust(Transform parent, string avatar, float x, float bottom, float height, float cutAt = 560, string outfit = Wardrobe.Plain)
        {
            var r = RigOf(avatar);
            // a character shown down to the feet does not fade at the bottom
            return Make(parent, avatar, r, Box(0, 0, r.Width, cutAt), x, bottom + height / 2, height / cutAt, cutAt >= r.Height ? 0 : 90, outfit);
        }

        /// <summary>The banker, who is painted into the room picture. Covers him in place.</summary>
        public static LiveFigure Banker(Transform room, float roomScale)
        {
            var r = RigOf("board_scene_concept");
            var area = Box(r.Head.x - r.HeadRadius, 4, r.Head.x + r.HeadRadius + 20, 590);
            Vector2 c = new Vector2(area.x + area.width / 2, area.y + area.height / 2);
            return Make(room, "board_scene_concept", r, area, (c.x - r.Width / 2) * roomScale, (r.Height / 2 - c.y) * roomScale, roomScale, 0);
        }

        private static LiveFigure Make(Transform parent, string name, Rig r, Rect part, float x, float y, float s, float fadeBottom, string outfit = Wardrobe.Plain)
        {
            var node = Ui.Node(parent, name, x, y, part.width * s, part.height * s);
            var f = node.gameObject.AddComponent<LiveFigure>();
            f.Setup(Ui.Art(name), r, Box(0, 0, r.Width, r.Height), part, s, fadeBottom, Mathf.Max(22, (int)(part.width / 12)), Mathf.Max(12, (int)(part.height / 18)));
            if (r.Face.width > 0) f.look = f.Layer("mood_" + name + "_joy", r.Face, 10, 9);
            f.lids = f.Layer("blink_" + name, r.Eyes, 8, 5);
            f.lids.color = new Color(1, 1, 1, 0);
            for (int i = 0; i < 3; i++)
            {
                int choice = Wardrobe.Choice(outfit, i);
                if (choice == 0) continue;
                var cloth = f.Layer("wear_" + name + "_" + Wardrobe.Parts[i], f.covers, f.columns, f.rows);
                cloth.twin = true;
                cloth.drawn = part;
                cloth.fade = fadeBottom;
                cloth.color = UITheme.Wear(i, choice);
                f.worn.Add(cloth);
            }
            int glasses = Wardrobe.Choice(outfit, Wardrobe.Glasses);
            if (glasses > 0) f.worn.Add(f.Layer("wear_" + name + "_glasses" + glasses, r.Face, 10, 9));
            return f;
        }

        /// <summary>A second picture that lies on this figure and moves with it.</summary>
        private LiveFigure Layer(string picture, Rect box, int nx, int ny)
        {
            var node = Ui.Node(transform, picture, 0, 0, drawn.width * scale, drawn.height * scale);
            var l = node.gameObject.AddComponent<LiveFigure>();
            l.Setup(Ui.Art(picture), rig, box, box, scale, 0, nx, ny);
            l.body = this;
            return l;
        }

        private void Setup(Sprite sprite, Rig r, Rect spriteCovers, Rect part, float s, float fadeBottom, int nx, int ny)
        {
            art = sprite; rig = r; covers = spriteCovers; drawn = part; scale = s; fade = fadeBottom; columns = nx; rows = ny;
            raycastTarget = false;
            clock = (float)Chance.NextDouble() * 10;
            nextBlink = clock + 1 + (float)Chance.NextDouble() * 3;
        }

        public void Wave() => wave = 2.2f;
        public void Cheer() => Feel(Mood.Joy, 2.6f);

        /// <summary>Show a feeling with the face and the body for a while.</summary>
        public void Feel(Mood m, float seconds)
        {
            mood = m;
            moodLeft = seconds;
            happy = m == Mood.Joy ? 1.7f : 0;
            if (m == Mood.Joy) wave = 1.7f;
        }
        public void Nod() => nod = 1f;
        /// <summary>Move the mouth for a while, as if saying something.</summary>
        public void Talk(float seconds) => talk = seconds;

        private void Update()
        {
            if (rig == null || body != null) return;
            float dt = Time.deltaTime;
            clock += dt;
            happy = Mathf.Max(0, happy - dt); wave = Mathf.Max(0, wave - dt); nod = Mathf.Max(0, nod - dt); talk = Mathf.Max(0, talk - dt);
            Mood now = moodLeft > 0 ? mood : Rest;
            moodLeft -= dt;
            if (now != shownMood)
            {
                // one expression goes before the next comes
                moodShown -= dt * 9;
                if (moodShown <= 0 || shownMood == Mood.None)
                {
                    moodShown = 0;
                    shownMood = now;
                    if (now != Mood.None && look != null) look.Picture("mood_" + gameObject.name + "_" + now.ToString().ToLowerInvariant());
                }
            }
            else moodShown = Mathf.Min(1, moodShown + dt * 6);
            float sorrow = Weight(Mood.Sad), gloat = Weight(Mood.Gloat), pride = Weight(Mood.Proud), rage = Weight(Mood.Angry), joy = Mathf.Min(1, happy * 2.5f), waving = Mathf.Min(1, wave * 2.5f);

            jaw = Mathf.Min(1, talk * 4) * Mathf.Max(0f, Mathf.Sin(clock * 19) * .6f + Mathf.Sin(clock * 11.3f) * .5f) * 9;
            breath = Mathf.Sin(clock * 2.1f);
            float idle = Mathf.Sin(clock * .83f) * 1.9f + Mathf.Sin(clock * 1.37f + 1) * 1.1f;
            headAngle = idle * (1 - Mathf.Max(sorrow, rage)) + gloat * Mathf.Sin(clock * 13) * 2.4f - pride * 5 + rage * Mathf.Sin(clock * 16) * 1.6f + joy * Mathf.Sin(clock * 9) * 3.2f + sorrow * (7 + Mathf.Sin(clock * 5) * 1.5f) + Mathf.Sin(nod * Mathf.PI * 3) * nod * 5;
            armAngle = rig.WaveDegrees * (waving * Mathf.Sin(clock * 11) + (1 - waving) * .22f * Mathf.Sin(clock * 1.6f + 2));
            hair = Mathf.Sin(clock * 1.25f - .6f) * 5 + joy * Mathf.Sin(clock * 9 - 1) * 9;
            float hop = Mathf.Abs(Mathf.Sin(happy * 7.4f)) * joy;
            lift = hop * 46 - sorrow * 14 + pride * 8 + gloat * Mathf.Abs(Mathf.Sin(clock * 6.5f)) * 9;
            squash = 1 + hop * .035f - joy * (1 - hop) * .03f;

            if (blinkStart < 0 && clock >= nextBlink) blinkStart = clock;
            lidsAt = 0;
            if (blinkStart >= 0)
            {
                float t = (clock - blinkStart) / .17f;
                lidsAt = Mathf.Clamp01(2.6f * (1 - Mathf.Abs(t * 2 - 1)));
                if (t >= 1) { blinkStart = -1; nextBlink = clock + (Chance.Next(5) == 0 ? .16f : 1.8f + (float)Chance.NextDouble() * 3.2f); }
            }
            // closed already when laughing; a blink would show open lids over the others
            if (moodShown > .1f && shownMood != Mood.None) lidsAt = 0;
            lids.color = new Color(1, 1, 1, lidsAt * color.a);
            stale = true;
            SetVerticesDirty();
            lids.SetVerticesDirty();
            if (look != null)
            {
                look.color = new Color(1, 1, 1, shownMood == Mood.None ? 0 : moodShown * color.a);
                look.SetVerticesDirty();
            }
            foreach (var w in worn)
            {
                Color c = w.color;
                w.color = new Color(c.r, c.g, c.b, color.a);
                w.SetVerticesDirty();
            }
        }

        private float Weight(Mood m) => shownMood == m ? moodShown : 0;

        private void Picture(string picture)
        {
            gameObject.name = picture;
            art = Ui.Art(picture);
            SetMaterialDirty();
        }

        /// <summary>The body's grid as it is bent now. Worked out once a frame.</summary>
        private Vector2[] Grid()
        {
            if (!stale && bent != null) return bent;
            stale = false;
            if (bent == null) bent = new Vector2[(columns + 1) * (rows + 1)];
            for (int j = 0, k = 0; j <= rows; j++)
                for (int i = 0; i <= columns; i++) bent[k++] = Bend(At(i, j));
            return bent;
        }

        // two columns next to each other at the seam: the hand's and the hair's
        private int SeamAt => (body == null || twin) && rig.SeamX > 0 ? (int)(rig.SeamX / drawn.width * columns) : -9;

        /// <summary>A crossing of the grid, in the picture at rest.</summary>
        private Vector2 At(int i, int j)
        {
            var p = new Vector2(drawn.x + drawn.width * i / columns, drawn.y + drawn.height * j / rows);
            int seam = SeamAt;
            if (i == seam) p.x = rig.SeamX - .05f; else if (i == seam + 1) p.x = rig.SeamX + .05f;
            return p;
        }

        private static float Smooth(float from, float to, float v)
        {
            float t = Mathf.Clamp01((v - from) / (to - from));
            return t * t * (3 - 2 * t);
        }

        private static Vector2 Turn(Vector2 p, Vector2 around, float degrees)
        {
            float a = degrees * Mathf.PI / 180, c = Mathf.Cos(a), s = Mathf.Sin(a), x = p.x - around.x, y = p.y - around.y;
            return new Vector2(around.x + x * c - y * s, around.y + x * s + y * c);
        }

        /// <summary>Where a point of the picture is right now.</summary>
        private Vector2 Bend(Vector2 p)
        {
            Vector2 q = p;
            if (jaw > 0)
            {
                // the chin and lower lip drop, the upper lip stays
                float dx = p.x - rig.Jaw.x, dy = p.y - rig.Jaw.y;
                float near = 1 - Smooth(.2f, 1, Mathf.Pow(dx * dx + dy * dy, .5f) / rig.JawReach);
                p.y += jaw * near * Smooth(-14, 4, dy);
            }
            if (rig.HeadRadius > 0)
            {
                float d = Mathf.Pow((p.x - rig.Head.x) * (p.x - rig.Head.x) + (p.y - rig.Head.y) * (p.y - rig.Head.y), .5f);
                float w = 1 - Smooth(rig.HeadRadius * .66f, rig.HeadRadius * .98f, d);
                q = Turn(p, rig.Neck, headAngle * .95f * w);
                q.y -= breath * 2.4f * w - Mathf.Abs(Mathf.Sin(nod * Mathf.PI * 2)) * 7 * w;
                // his chest breathes, and the hand with the money moves
                d = Mathf.Pow((p.x - 400) * (p.x - 400) + (p.y - 440) * (p.y - 440) * .7f, .5f);
                q.y -= breath * 2.6f * (1 - Smooth(40, 135, d));
                d = Mathf.Pow((p.x - rig.Hair.x) * (p.x - rig.Hair.x) + (p.y - rig.Hair.y) * (p.y - rig.Hair.y), .5f);
                float hand = 1 - Smooth(26, 74, d), busy = Mathf.Min(1, wave * 2.5f);
                q.y -= hand * (Mathf.Sin(clock * 1.5f) * 4 + busy * (10 + Mathf.Sin(clock * 9) * 12));
                q.x += hand * busy * Mathf.Sin(clock * 5) * 4;
                return q;
            }
            q = p;
            float beside = 1 - Smooth(rig.Arm.xMax - 8, rig.Arm.xMax + 14, p.x); // 1 on the arm's side
            if (rig.SeamX > 0)
            {
                float above = 1 - Smooth(rig.SeamY - 8, rig.SeamY + 24, p.y);
                beside += ((p.x < rig.SeamX ? 1 : 0) - beside) * above;
            }
            float arm = rig.ArmIsLevel
                ? (1 - Smooth(rig.Elbow.x - 95, rig.Elbow.x - 5, p.x)) * Smooth(rig.Arm.yMin - 14, rig.Arm.yMin + 14, p.y) * (1 - Smooth(rig.Arm.yMax, rig.Arm.yMax + 20, p.y))
                : beside * (1 - Smooth(rig.Elbow.y - 110, rig.Elbow.y, p.y)) * Smooth(rig.Arm.yMin - 14, rig.Arm.yMin, p.y);
            bool upright = !rig.ArmIsLevel;
            q = Turn(q, rig.Elbow, armAngle * arm);
            float head = (1 - Smooth(rig.Neck.y - 34, rig.Neck.y + 22, p.y)) * (upright ? 1 - beside * Smooth(rig.Arm.yMin - 14, rig.Arm.yMin, p.y) : 1);
            q = Turn(q, rig.Neck, headAngle * head);
            if (rig.HairRadius > 0)
            {
                float d = Mathf.Pow((p.x - rig.Hair.x) * (p.x - rig.Hair.x) + (p.y - rig.Hair.y) * (p.y - rig.Hair.y), .5f);
                q.x += hair * (1 - Smooth(rig.HairRadius * .25f, rig.HairRadius, d));
            }
            float chest = 1 - Smooth(rig.Neck.y + 30, 560, p.y);
            q.y -= breath * 3.2f * chest;
            q.x += (p.x - rig.Neck.x) * .007f * breath * chest * Smooth(rig.Neck.y - 20, rig.Neck.y + 90, p.y);
            // hop with stretch, measured from the cut line
            float bottom = drawnBottom;
            q.x = rig.Neck.x + (q.x - rig.Neck.x) * (2 - squash);
            q.y = bottom + (q.y - bottom) * squash - lift;
            return q;
        }

        private float drawnBottom => drawn.yMax;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (rig == null) return;
            var pose = body != null ? body : this;
            Rect frame = pose.drawn;
            var grid = body == null || twin ? pose.Grid() : null;
            int w = columns + 1, seamAt = SeamAt;
            for (int j = 0; j <= rows; j++)
                for (int i = 0; i <= columns; i++)
                {
                    var p = At(i, j);
                    Vector2 q = grid != null ? grid[j * w + i] : pose.Bend(p);
                    Color c = color;
                    if (fade > 0) c.a *= Mathf.Clamp01((drawn.yMax - p.y) / fade);
                    vh.AddVert(new Vector3((q.x - frame.x - frame.width / 2) * scale, (frame.y + frame.height / 2 - q.y) * scale, 0), c,
                        new Vector2((p.x - covers.x) / covers.width, 1 - (p.y - covers.y) / covers.height));
                }
            for (int j = 0; j < rows; j++)
                for (int i = 0; i < columns; i++)
                {
                    if (i == seamAt && drawn.y + drawn.height * (j + 1) / rows < rig.SeamY) continue;
                    int a = j * w + i;
                    vh.AddTriangle(a, a + 1, a + w + 1);
                    vh.AddTriangle(a + w + 1, a + w, a);
                }
        }
    }

    /// <summary>A round portrait that blinks, shows feelings and wears the player's colours.</summary>
    public class LiveFace : MonoBehaviour
    {
        private static readonly System.Random Chance = new System.Random();
        private Image lids, look;
        private string avatar;
        private float wait, moodLeft;
        private Mood mood, shown;

        /// <summary>The expression to go back to.</summary>
        public Mood Rest;

        public static Image Make(Transform parent, string avatar, float x, float y, float size, string outfit = Wardrobe.Plain, float ax = .5f, float ay = .5f)
        {
            var face = Ui.Img(parent, "face_" + avatar, x, y, size, size, null, ax, ay);
            var live = face.gameObject.AddComponent<LiveFace>();
            string who = live.avatar = avatar.Substring(7);
            live.lids = Ui.Img(face.transform, "face_blink_" + who, 0, 0, size, size, new Color(1, 1, 1, 0));
            live.look = Ui.Img(face.transform, "face_mood_" + who + "_joy", 0, 0, size, size, new Color(1, 1, 1, 0));
            for (int i = 0; i < 3; i++)
                if (Wardrobe.Choice(outfit, i) > 0) Ui.Img(face.transform, "wear_face_" + who + "_" + Wardrobe.Parts[i], 0, 0, size, size, UITheme.Wear(i, Wardrobe.Choice(outfit, i)));
            int glasses = Wardrobe.Choice(outfit, Wardrobe.Glasses);
            if (glasses > 0) Ui.Img(face.transform, "wear_face_" + who + "_glasses" + glasses, 0, 0, size, size);
            live.wait = 1 + (float)Chance.NextDouble() * 4;
            return face;
        }

        /// <summary>Show a feeling for a while; the portrait grows so that it is seen.</summary>
        public void Feel(Mood m, float seconds) { mood = m; moodLeft = seconds; }

        private void Update()
        {
            moodLeft -= Time.deltaTime;
            Mood now = moodLeft > 0 ? mood : Rest;
            if (now != shown)
            {
                shown = now;
                look.color = new Color(1, 1, 1, now == Mood.None ? 0 : 1);
                if (now != Mood.None) look.sprite = Ui.Art("face_mood_" + avatar + "_" + now.ToString().ToLowerInvariant());
            }
            float s = Mathf.MoveTowards(transform.localScale.x, moodLeft > 0 ? 1.24f : 1, Time.deltaTime * 2);
            if (s != transform.localScale.x) transform.localScale = new Vector3(s, s, 1);

            wait -= Time.deltaTime;
            if (wait > .13f) return;
            float closed = wait > 0 && shown == Mood.None ? 1 : 0;
            if (lids.color.a != closed) lids.color = new Color(1, 1, 1, closed);
            if (wait <= 0) wait = 2 + (float)Chance.NextDouble() * 4;
        }
    }
}
