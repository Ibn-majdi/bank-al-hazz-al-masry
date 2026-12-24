using System;
using UnityEngine;
using UnityEngine.UI;

namespace BankAlHazz.UI
{
    /// <summary>
    /// The teacher of the training match: the banker's words in a bubble, and a
    /// golden arrow at the button they are about. The bubble goes where it covers
    /// nothing that is needed: beside the banker, beside the board, or under a dialog's buttons.
    /// </summary>
    public class Coach : MonoBehaviour
    {
        public enum Place { Room, Board, Dialog }

        /// <summary>Where the buttons of the match are; a later one wins.</summary>
        public Transform[] Where;
        public Transform Dialogs;
        public Action Skip;

        private Lesson shown;
        private Place place;
        private RectTransform bubble, arrow;
        private Transform target;
        private float clock, shake;
        private bool beside; // the arrow stands beside a wide button, over a small one

        public void Hide()
        {
            if (shown == null) return;
            shown = null;
            Point(null);
            Ui.Clear(transform);
            bubble = null;
        }

        /// <summary>The wrong button: say it again.</summary>
        public void Nudge() { shake = .5f; Sfx.Play("sad", .4f, 1.4f); }

        /// <summary>Called every frame while a lesson waits for its decision.</summary>
        public void Show(Lesson lesson, int number, int count, Place at)
        {
            if (lesson != shown || at != place || bubble == null)
            {
                shown = lesson;
                place = at;
                Draw(number, count);
            }
            clock += Time.deltaTime;
            Follow(lesson);
            shake = Mathf.Max(0, shake - Time.deltaTime);
            float s = 1 + Mathf.Sin(shake * 40) * shake * .08f;
            bubble.localScale = new Vector3(s, s, 1);
        }

        private void Draw(int number, int count)
        {
            Ui.Clear(transform);
            float width = ((RectTransform)transform).rect.width, w, h, size;
            string text = Localization.Get(shown.Text);
            if (place == Place.Board)
            {
                w = Mathf.Min(410, width / 2 - BoardView.Size / 2 - 40); h = 500; size = 31;
                bubble = Ui.Node(transform, "coach", 24 + w / 2, -236 - h / 2, w, h, 0, 1);
            }
            else if (place == Place.Dialog)
            {
                w = 700; h = 176; size = 28;
                bubble = Ui.Node(transform, "coach", 590, 6 + h / 2, w, h, .5f, 0);
            }
            else
            {
                float from = width * .41f, to = width - 24 - 350 - 24;
                w = Mathf.Min(900, to - from); h = 196; size = 31;
                bubble = Ui.Node(transform, "coach", from + w / 2, -24 - h / 2, w, h, 0, 1);
                var tip = Ui.Img(bubble, "ui_tile", -w / 2, 0, 38, 38, UITheme.Gold500); // towards the banker
                tip.transform.localRotation = Quaternion.Euler(0, 0, 45);
            }
            Ui.Card(bubble, 0, 0, w, h, UITheme.Gold500);
            Ui.Img(bubble, "ui_card", 0, 0, w - 10, h - 10, UITheme.Surface);
            string steps = number + " / " + count;
            Action skip = () => Skip();
            if (place == Place.Board)
            {
                Ui.Img(bubble, "face_banker_concept", 0, h / 2 - 66, 110, 110);
                Ui.Txt(bubble, text, 0, -4, w - 44, h - 230, size, UITheme.Primary900, TextAnchor.MiddleCenter, true);
                Ui.Txt(bubble, steps, 0, -h / 2 + 104, 160, 40, UITheme.Caption, UITheme.InkMuted, TextAnchor.MiddleCenter, true);
                SkipButton(0, -h / 2 + 50, 250, skip);
                return;
            }
            int d = Ui.Dir;
            const float side = 172; // face or steps, and the way out
            Ui.Img(bubble, "face_banker_concept", (w / 2 - 62) * d, 0, 100, 100);
            Ui.Txt(bubble, text, (side - 124) / 2 * d, 2, w - side - 134, h - 16, size, UITheme.Primary900, TextAnchor.MiddleCenter, true);
            Ui.Txt(bubble, steps, -(w / 2 - side / 2 - 4) * d, 36, side - 20, 40, UITheme.Caption + 2, UITheme.InkMuted, TextAnchor.MiddleCenter, true);
            // the city on auction is not anybody's yet, so nothing can be given away here
            if (shown.Choice != MatchAction.Bid) SkipButton(-(w / 2 - side / 2 - 4) * d, -26, side - 20, skip);
        }

        private void SkipButton(float x, float y, float w, Action skip) =>
            Ui.Btn(bubble, Localization.Get("tr_skip"), x, y, w, 66, UITheme.SurfaceAlt, skip, null, .5f, .5f, UITheme.Primary700).gameObject.name = "skip";

        // ---- the arrow ---------------------------------------------------------------------

        private void Follow(Lesson lesson)
        {
            Transform best = null;
            bool inDialog = place == Place.Dialog;
            foreach (string name in lesson.Targets)
                foreach (var root in Where)
                    if (!inDialog || root == Dialogs) best = Find(root, name) ?? best;
            if (best == null && inDialog) best = Find(Dialogs, "close"); // something else is open: out of here first
            if (best != target || arrow == null) Point(best);
            if (target == null || arrow == null) return;
            float beat = Mathf.Sin(clock * 6), off = 12 + 10 * beat;
            var size = ((RectTransform)target).rect;
            arrow.anchoredPosition = beside ? new Vector2(-size.width / 2 - 22 - off, 0) : new Vector2(0, size.height / 2 + 22 + off);
            float s = 1.03f + .03f * beat;
            target.localScale = new Vector3(s, s, 1);
        }

        /// <summary>The last visible thing with this name.</summary>
        private static Transform Find(Transform root, string name)
        {
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                var t = root.GetChild(i);
                if (!t.gameObject.activeSelf) continue;
                var found = t.gameObject.name == name ? t : Find(t, name);
                if (found != null) return found;
            }
            return null;
        }

        private void Point(Transform to)
        {
            if (arrow != null) Destroy(arrow.gameObject);
            arrow = null;
            if (target != null) target.localScale = new Vector3(1, 1, 1);
            target = to;
            if (to == null) return;
            beside = ((RectTransform)to).rect.width > 300;
            arrow = Ui.Node(to, "arrow", 0, 0, 0, 0);
            arrow.localRotation = Quaternion.Euler(0, 0, beside ? 90 : 0); // drawn pointing down
            for (int layer = 0; layer < 2; layer++)
            {
                float fat = layer == 0 ? 12 : 0;
                Color c = layer == 0 ? UITheme.Primary900 : UITheme.Gold500;
                Ui.Img(arrow, "ui_pill", 0, 24, 18 + fat, 62 + fat, c);
                foreach (int side in new[] { -1, 1 })
                    Ui.Img(arrow, "ui_pill", side * 14, 8, 48 + fat, 18 + fat, c).transform.localRotation = Quaternion.Euler(0, 0, 45 * side);
            }
        }
    }
}
