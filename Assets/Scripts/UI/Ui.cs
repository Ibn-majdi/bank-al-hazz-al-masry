using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BankAlHazz.UI
{
    /// <summary>
    /// Builds uGUI objects from code. Positions are the element's centre, in
    /// design pixels (1080 wide), measured from an anchor point of the parent:
    /// (.5,.5) centre, (.5,1) top edge, (.5,0) bottom edge.
    /// </summary>
    public static class Ui
    {
        private static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        private static Font bold, semi;

        /// <summary>1 in Arabic, -1 in English: multiply an x to mirror a layout.</summary>
        public static int Dir => Localization.Current == Language.Arabic ? 1 : -1;

        public static Sprite Art(string name)
        {
            Sprite s;
            if (!sprites.TryGetValue(name, out s) || s == null)
            {
                s = Resources.Load<Sprite>("Art/" + name);
                if (s == null) Debug.LogError("Missing art: " + name);
                sprites[name] = s;
            }
            return s;
        }

        public static RectTransform Node(Transform parent, string name, float x, float y, float w, float h, float ax = .5f, float ay = .5f)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(ax, ay);
            rt.pivot = new Vector2(.5f, .5f);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(x, y);
            return rt;
        }

        public static RectTransform Fill(Transform parent, string name)
        {
            var rt = Node(parent, name, 0, 0, 0, 0);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            return rt;
        }

        /// <summary>A layer over the whole display, also behind the camera hole, for a screen that keeps clear of it.</summary>
        public static RectTransform Bleed(Transform screen, string name)
        {
            var rt = Fill(screen, name);
            rt.gameObject.AddComponent<FullBleed>().Fit();
            return rt;
        }

        /// <summary>A point to build a group around: children anchored to it are placed from here, at its scale.</summary>
        public static RectTransform Group(Transform parent, string name, float x, float y, float scale, float ax, float ay)
        {
            var rt = Node(parent, name, x, y, 0, 0, ax, ay);
            rt.localScale = new Vector3(scale, scale, 1);
            return rt;
        }

        /// <summary>The harbour at sunset. It is a tall picture, so it goes on mirrored to both sides.</summary>
        public static void Harbour(Transform screen)
        {
            var back = Bleed(screen, "harbour");
            const float w = 1404, h = 2808;
            for (int i = -1; i <= 1; i++)
                Img(back, "main_menu_bg", i * (w - 2), 260, w, h).transform.localScale = new Vector3(i == 0 ? 1 : -1, 1, 1);
        }

        public static Image Img(Transform parent, string art, float x, float y, float w, float h, Color? tint = null, float ax = .5f, float ay = .5f)
        {
            return Paint(Node(parent, art, x, y, w, h, ax, ay), art, tint);
        }

        /// <summary>Put a sprite on a node. The ui_ shapes stretch from their middle.</summary>
        public static Image Paint(RectTransform rt, string art, Color? tint = null)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = Art(art);
            img.color = tint ?? Color.white;
            img.raycastTarget = false;
            if (art == "ui_pill" || art == "ui_card" || art == "ui_tile" || art == "ui_shadow")
            {
                img.type = Image.Type.Sliced;
                if (art == "ui_pill") img.pixelsPerUnitMultiplier = 112f / Mathf.Max(1f, Mathf.Min(rt.sizeDelta.x, rt.sizeDelta.y));
            }
            else if (!art.StartsWith("ui_")) img.preserveAspect = true;
            return img;
        }

        public static Image Card(Transform parent, float x, float y, float w, float h, Color? tint = null, float ax = .5f, float ay = .5f)
        {
            Img(parent, "ui_shadow", x, y - 10, w + 56, h + 56, new Color(.05f, .12f, .32f, .22f), ax, ay);
            return Img(parent, "ui_card", x, y, w, h, tint ?? UITheme.Surface, ax, ay);
        }

        public static Text Txt(Transform parent, string content, float x, float y, float w, float h, float size, Color color,
            TextAnchor align = TextAnchor.MiddleCenter, bool heavy = false, float ax = .5f, float ay = .5f)
        {
            if (bold == null) { bold = Resources.Load<Font>("Fonts/Cairo-ExtraBold"); semi = Resources.Load<Font>("Fonts/Cairo-SemiBold"); }
            var t = Node(parent, "text", x, y, w, h, ax, ay).gameObject.AddComponent<Text>();
            t.font = heavy ? bold : semi;
            t.fontSize = Mathf.RoundToInt(size);
            t.color = color;
            t.alignment = align;
            t.raycastTarget = false;
            t.lineSpacing = .8f; // Cairo has tall line metrics
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            Set(t, content);
            return t;
        }

        /// <summary>
        /// Wrap here, not in Unity: Arabic is stored in visual order, so Unity
        /// would put the end of the sentence on the first line.
        /// </summary>
        public static void Set(Text t, string content)
        {
            var settings = t.GetGenerationSettings(Vector2.zero);
            settings.scaleFactor = 1f;
            float max = t.rectTransform.sizeDelta.x;
            // A single word that is too wide cannot wrap, so make the text smaller.
            foreach (string word in (content ?? "").Split(' ', '\n'))
                while (t.fontSize > 12 && t.cachedTextGenerator.GetPreferredWidth(ArabicShaper.Shape(word), settings) > max)
                {
                    t.fontSize--;
                    settings = t.GetGenerationSettings(Vector2.zero);
                    settings.scaleFactor = 1f;
                }
            var lines = new List<string>();
            foreach (string paragraph in (content ?? "").Split('\n'))
            {
                string line = "";
                foreach (string word in paragraph.Split(' '))
                {
                    string longer = line.Length == 0 ? word : line + " " + word;
                    if (line.Length > 0 && t.cachedTextGenerator.GetPreferredWidth(ArabicShaper.Shape(longer), settings) > max)
                    {
                        lines.Add(ArabicShaper.Shape(line));
                        line = word;
                    }
                    else line = longer;
                }
                lines.Add(ArabicShaper.Shape(line));
            }
            t.text = string.Join("\n", lines.ToArray());
        }

        public static Button Clickable(Image img, Action onClick, bool animate = true)
        {
            img.raycastTarget = true;
            var b = img.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.targetGraphic = img;
            b.onClick.AddListener(() => { Sfx.Play("tap"); onClick(); });
            if (animate) img.gameObject.AddComponent<PressScale>();
            return b;
        }

        public static Button Btn(Transform parent, string label, float x, float y, float w, float h, Color fill, Action onClick,
            string icon = null, float ax = .5f, float ay = .5f, Color? ink = null)
        {
            var root = Node(parent, "button", x, y, w, h, ax, ay);
            var face = Paint(root, "ui_pill", fill);
            // darker lower lip, so the button reads as a solid object
            var lip = Img(root, "ui_pill", 0, -h * .06f, w, h, new Color(fill.r * .72f, fill.g * .72f, fill.b * .72f, 1f));
            var top = Img(root, "ui_pill", 0, h * .03f, w, h * .94f, fill);
            lip.raycastTarget = top.raycastTarget = false;
            float size = Mathf.Min(38f, h * .36f);
            float shift = icon == null ? 0 : h * .32f;
            Txt(root, label, -shift * Dir, h * .04f, w - h * .5f - shift * 2, h, size, ink ?? Color.white, TextAnchor.MiddleCenter, true);
            if (icon != null) Img(root, icon, (w / 2 - h * .55f) * Dir, h * .03f, h * .68f, h * .68f);
            return Clickable(face, onClick);
        }

        public static Button IconBtn(Transform parent, string icon, float x, float y, float size, Action onClick, float ax = .5f, float ay = .5f)
        {
            var root = Node(parent, "icon-button", x, y, size, size, ax, ay);
            var face = Paint(root, "ui_circle", UITheme.Line);
            Img(root, "ui_circle", 0, 2, size - 6, size - 6, UITheme.Surface);
            Img(root, icon, 0, 2, size * .6f, size * .6f);
            return Clickable(face, onClick);
        }

        /// <summary>The round logo with the game's name bent along its ribbon. w is the logo's width.</summary>
        public static RectTransform Logo(Transform parent, float x, float y, float w, bool subtitle, float ax = .5f, float ay = .5f)
        {
            float k = w / 512; // the picture is 512 x 422
            var root = Node(parent, "logo", x, y, w, 422 * k, ax, ay);
            Img(root, "game_logo", 0, 0, w, 422 * k);
            var title = Txt(root, Localization.Get("app_name"), 1.5f * k, -90 * k, 360 * k, 80 * k, (Dir > 0 ? 42 : 30) * k, Color.white, TextAnchor.MiddleCenter, true);
            title.gameObject.AddComponent<ArcText>().Radius = 617 * k;
            var shade = title.gameObject.AddComponent<Shadow>();
            shade.effectColor = new Color(.04f, .13f, .4f, .75f);
            shade.effectDistance = new Vector2(0, -2.5f * k);
            if (!subtitle) return root;
            float wide = (Dir > 0 ? 216 : 252) * k;
            Img(root, "ui_pill", 0, -196 * k, wide + 12, 70 * k + 12, Color.white);
            Img(root, "ui_pill", 0, -196 * k, wide, 70 * k, UITheme.Primary700);
            Txt(root, Localization.Get("subtitle"), 0, -194 * k, wide - 30 * k, 70 * k, (Dir > 0 ? 42 : 32) * k, UITheme.Gold200, TextAnchor.MiddleCenter, true);
            return root;
        }

        public static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(t.GetChild(i).gameObject);
        }

        // ---- motion ------------------------------------------------------

        public static float OutQuad(float t) => 1 - (1 - t) * (1 - t);
        public static float OutCubic(float t) => 1 - (1 - t) * (1 - t) * (1 - t);
        public static float InOut(float t) => t < .5f ? 4 * t * t * t : 1 - Mathf.Pow(-2 * t + 2, 3) / 2;
        public static float OutBack(float t) { float u = t - 1; return 1 + 2.4f * u * u * u + 1.4f * u * u; }

        /// <summary>Skip all motion: used to catch up with an online match.</summary>
        public static bool Fast;

        /// <summary>Drive step(0..1) for a time. Always finishes on exactly 1.</summary>
        public static IEnumerator Tween(float seconds, Func<float, float> ease, Action<float> step)
        {
            if (Fast) seconds = 0;
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                step(ease(t / seconds));
                yield return null;
            }
            step(1f);
        }

        public static IEnumerator Wait(float seconds)
        {
            for (float t = 0; t < seconds && !Fast; t += Time.deltaTime) yield return null;
        }

        public static IEnumerator PopIn(RectTransform rt) =>
            Tween(.32f, OutBack, k => { float s = .86f + .14f * k; rt.localScale = new Vector3(s, s, 1); });
    }

    /// <summary>Stretches a full-size child of a screen from the safe area to the whole display.</summary>
    public class FullBleed : MonoBehaviour
    {
        public void Fit()
        {
            var safe = App.Instance.SafeArea;
            Vector2 a = safe.anchorMin, b = safe.anchorMax;
            Rect r = safe.rect;
            float w = r.width / Mathf.Max(.01f, b.x - a.x), h = r.height / Mathf.Max(.01f, b.y - a.y);
            var rt = (RectTransform)transform;
            rt.sizeDelta = new Vector2(w - r.width, h - r.height);
            rt.anchoredPosition = new Vector2((1 - a.x - b.x) / 2 * w, (1 - a.y - b.y) / 2 * h);
        }

        private void Update() => Fit();
    }

    /// <summary>Button press: 1 to 0.94 while held.</summary>
    public class PressScale : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        private float target = 1f, current = 1f;
        public void OnPointerDown(PointerEventData e) { target = .94f; }
        public void OnPointerUp(PointerEventData e) { target = 1f; }
        private void Update()
        {
            if (current == target) return;
            current = Mathf.MoveTowards(current, target, Time.deltaTime * .7f);
            transform.localScale = new Vector3(current, current, 1f);
        }
    }
}
