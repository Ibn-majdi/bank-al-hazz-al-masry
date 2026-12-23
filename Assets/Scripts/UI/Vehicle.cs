using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace BankAlHazz.UI
{
    /// <summary>
    /// A player's piece. At rest it is a model on its golden stand; on the road
    /// it leaves the stand, its wheels turn, and each kind moves in its own way.
    /// </summary>
    public class Vehicle : MonoBehaviour
    {
        private const float Rest = 72, Road = 100;

        private string kind;
        private int frames;
        private RectTransform body, shadow, ring;
        private Transform dust;
        private Image picture;
        private float clock, wheels, nextPuff, facing = 1, nose, lift;
        private bool driving;

        public static Vehicle Make(Transform parent, Transform dustLayer, int seat, string kind)
        {
            var root = Ui.Node(parent, "pawn", 0, 0, 64, 64);
            var v = root.gameObject.AddComponent<Vehicle>();
            v.kind = kind;
            v.frames = kind == "tuktuk" || kind == "private_jet" ? 1 : 4;
            v.dust = dustLayer;
            v.shadow = Ui.Img(root, "ui_glow", 0, -16, 84, 44, new Color(0, 0, .08f, .75f)).rectTransform;
            v.ring = Ui.Img(root, "ui_circle", 0, -14, 58, 32, UITheme.Players[seat]).rectTransform;
            v.body = Ui.Node(root, "vehicle", 0, 14, Rest, Rest);
            v.picture = Ui.Paint(v.body, "pawn_" + v.kind);
            return v;
        }

        /// <summary>Off the stand: the horn, bell or engine, and a little crouch before it goes.</summary>
        public IEnumerator SetOff(bool toRight)
        {
            driving = true;
            Sfx.Play("start_" + kind, .8f);
            float side = toRight ? 1 : -1, from = facing;
            yield return Ui.Tween(.3f, Ui.InOut, k =>
            {
                facing = from + (side - from) * k;
                if (k > .4f) picture.sprite = Ui.Art("ride_" + kind + "_0");
                float size = Rest + (Road - Rest) * k;
                body.sizeDelta = new Vector2(size, size);
                ring.localScale = new Vector3(1 - k, 1 - k, 1);
                lift = Mathf.Sin(k * Mathf.PI) * 16;
                nose = Mathf.Sin(k * Mathf.PI) * -5;
                Show(0);
            });
        }

        /// <summary>
        /// One frame on the road. ahead is where the front points, speed runs from
        /// 0 to 1, push is 1 when speeding up and -1 when braking.
        /// </summary>
        public void Drive(Vector2 ahead, float speed, float push, bool reverse)
        {
            float dt = Time.deltaTime;
            clock += dt;
            // Turn around like a card on corners; look uphill and downhill on the board's sides.
            if (Mathf.Abs(ahead.x) > .35f) facing = Mathf.MoveTowards(facing, ahead.x > 0 ? 1 : -1, dt * 9);
            float slope = ahead.y * 30, pitch = 0;
            lift = 0;
            switch (kind)
            {
                case "bicycle": // rocks from pedal to pedal
                    pitch = Mathf.Sin(clock * 11) * 4.5f * speed + push * 5;
                    lift = Mathf.Abs(Mathf.Sin(clock * 11)) * 3 * speed;
                    break;
                case "scooter": // glides and leans
                    pitch = push * 9 + Mathf.Sin(clock * 4) * 1.5f;
                    lift = 2 + Mathf.Sin(clock * 5) * 2;
                    break;
                case "tuktuk": // shakes, and jumps on every bump
                    pitch = Mathf.Sin(clock * 47) * 1.6f + push * 6;
                    lift = Mathf.Abs(Mathf.Sin(clock * 53)) * 1.8f + Mathf.Pow(Mathf.Abs(Mathf.Sin(clock * 7)), 6) * 9 * speed;
                    break;
                case "limousine": // long and soft: hardly moves at all
                    pitch = push * 4 + Mathf.Sin(clock * 3) * .8f;
                    lift = Mathf.Abs(Mathf.Sin(clock * 6)) * 1.2f * speed;
                    break;
                case "private_jet": // takes off, banks a little and comes down to brake
                    pitch = push * 14 + Mathf.Sin(clock * 3) * 2;
                    lift = 34 * Mathf.Clamp01(speed * 1.6f) + Mathf.Sin(clock * 4) * 3;
                    break;
                default: // heavy: lifts its nose to start, dives to brake
                    pitch = push * 8;
                    lift = Mathf.Abs(Mathf.Sin(clock * 13)) * 1.5f * speed;
                    break;
            }
            nose += (slope + pitch - nose) * Mathf.Min(1, dt * 14);
            wheels += speed * dt * (reverse ? -26 : 26);
            Show(((int)wheels % frames + frames) % frames);
            Sfx.Road("ride_" + kind, .35f + .65f * speed, .75f + .5f * speed + Mathf.Max(0, push) * .12f);

            nextPuff -= dt * (.3f + speed);
            if (nextPuff > 0 || Ui.Fast) return;
            nextPuff = kind == "scooter" ? .035f : .07f;
            Vector2 behind = ((RectTransform)transform).anchoredPosition + ahead * (reverse ? 36 : -36) + new Vector2(0, -12);
            if (kind == "private_jet") Fading.Make(dust, "ui_circle", behind + new Vector2(0, 14 + lift), 13, new Color(1, 1, 1, .7f), .8f, 1.9f, Vector2.zero);
            else if (kind == "scooter") Fading.Make(dust, "ui_glow", behind, 34, new Color(.35f, .95f, .85f, .75f), .4f, .3f, Vector2.zero);
            else
            {
                float jitter = Mathf.Sin(clock * 91) * 8;
                var smoke = kind == "tuktuk" ? new Color(.42f, .46f, .55f, .5f) : new Color(.72f, .76f, .84f, .5f);
                Fading.Make(dust, "ui_circle", behind + new Vector2(jitter, jitter * .5f), kind == "bicycle" ? 9 : 15, smoke, .5f, 2.2f, new Vector2(ahead.x * -30, 34));
            }
        }

        /// <summary>The brakes: the nose dips, then the piece hops back on its stand.</summary>
        public IEnumerator Park()
        {
            Sfx.RoadEnd();
            Sfx.Play("brake", .8f);
            float from = nose;
            yield return Ui.Tween(.16f, Ui.OutQuad, k => { nose = from + (-9 - from) * k; lift = 0; Show(0); });
            float side = facing < 0 ? -1 : 1;
            facing = side;
            yield return Ui.Tween(.26f, k => k, k =>
            {
                if (k > .5f) picture.sprite = Ui.Art("pawn_" + kind);
                float size = Road + (Rest - Road) * Ui.OutBack(k), grow = Mathf.Max(0, Ui.OutBack(k));
                body.sizeDelta = new Vector2(size, size);
                ring.localScale = new Vector3(grow, grow, 1);
                nose = -9 * (1 - k);
                lift = Mathf.Sin(k * Mathf.PI) * 20;
                Show(0);
            });
            driving = false;
            picture.sprite = Ui.Art("pawn_" + kind);
        }

        private void Show(int frame)
        {
            if (driving && picture.sprite.name.StartsWith("ride")) picture.sprite = Ui.Art("ride_" + kind + "_" + frame);
            // never thinner than a sliver, so the turn does not blink
            float f = Mathf.Abs(facing) < .12f ? (facing < 0 ? -.12f : .12f) : facing;
            body.localScale = new Vector3(f, 1, 1);
            body.localRotation = Quaternion.Euler(0, 0, (f < 0 ? -nose : nose));
            body.anchoredPosition = new Vector2(0, 14 + lift);
            float s = (driving ? 1.25f : 1) - lift * .012f;
            shadow.localScale = new Vector3(s, s, 1);
        }

        private void OnDestroy() { if (driving) Sfx.RoadEnd(); }
    }

    /// <summary>A picture that grows, drifts and disappears by itself: dust, light, a lit square.</summary>
    public class Fading : MonoBehaviour
    {
        private Image image;
        private Color colour;
        private Vector2 drift;
        private float life, age, grow;

        public static Fading Make(Transform parent, string art, Vector2 at, float size, Color c, float seconds, float growTo, Vector2 move) =>
            Make(parent, art, at, new Vector2(size, size), c, seconds, growTo, move);

        public static Fading Make(Transform parent, string art, Vector2 at, Vector2 size, Color c, float seconds, float growTo, Vector2 move)
        {
            var img = Ui.Img(parent, art, at.x, at.y, size.x, size.y, c);
            var f = img.gameObject.AddComponent<Fading>();
            f.image = img; f.colour = c; f.life = seconds; f.grow = growTo; f.drift = move;
            return f;
        }

        private void Update()
        {
            age += Time.deltaTime;
            float k = age / life;
            if (k >= 1) { Destroy(gameObject); return; }
            float s = 1 + (grow - 1) * Ui.OutQuad(k);
            transform.localScale = new Vector3(s, s, 1);
            image.color = new Color(colour.r, colour.g, colour.b, colour.a * (1 - k));
            image.rectTransform.anchoredPosition += drift * Time.deltaTime;
        }
    }
}
