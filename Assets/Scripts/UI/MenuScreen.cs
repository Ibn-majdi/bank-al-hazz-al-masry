using System;
using UnityEngine;

namespace BankAlHazz.UI
{
    public class MenuScreen : MonoBehaviour
    {
        public static readonly string[] Avatars = { "avatar_03_alexandrian", "avatar_04_student", "avatar_01_businessman", "avatar_02_businesswoman" };
        private MatchSetup setup;
        private RectTransform panel;
        private float width;

        private void Start()
        {
            setup = App.Instance.Setup;
            Build();
        }

        private void Build()
        {
            Ui.Clear(transform);
            Ui.Harbour(transform);
            var size = ((RectTransform)transform).rect;
            width = size.width;
            float side = Mathf.Clamp(width / 4, 475, 560) * Ui.Dir;

            // One half: the logo in the sky and the characters under it.
            Ui.Logo(transform, side, size.height / 2 + 200, 610, true, .5f, 0);
            Characters(Ui.Group(transform, "characters", side, 0, .93f, .5f, 0), 195, setup.Avatar, i => { setup.Avatar = i; Build(); });

            // The other half: the choices and the way into a match.
            panel = Ui.Group(transform, "choices", -side, size.height / 2 - 540, 1, .5f, 0);
            Ui.Card(panel, 0, 478, 900, 836);
            Choice("opponents", 848, new[] { 1, 2, 3 }, setup.Opponents, v => setup.Opponents = v);
            Choice("board_size", 652, new[] { 28, 32, 40 }, setup.BoardSize, v => setup.BoardSize = v);
            Choice("match_time", 456, new[] { 15, 30, 45, 60 }, setup.Minutes, v => setup.Minutes = v);
            bool online = App.Instance.Service != null;
            Ui.Btn(panel, Localization.Get("start_match"), 176 * Ui.Dir, 164, 480, 128, UITheme.Primary600, () => App.Instance.ShowMatch(), "icon_dice");
            Ui.Btn(panel, Localization.Get("online") + (online ? "" : " - " + Localization.Get("soon")), -256 * Ui.Dir, 164, 340, 116, online ? UITheme.Success : UITheme.SurfaceAlt,
                () => { if (online) App.Instance.ShowOnline(); }, null, .5f, .5f, online ? Color.white : UITheme.InkMuted);

            Ui.Btn(panel, Localization.Pick("English", "عربي"), 330 * Ui.Dir, 984, 230, 80, UITheme.Surface, () =>
            {
                Localization.Current = Localization.Current == Language.Arabic ? Language.English : Language.Arabic;
                Build();
            }, null, .5f, .5f, UITheme.Primary700);
            Ui.IconBtn(panel, "icon_sound", -390 * Ui.Dir, 984, 96, () => { Sfx.Muted = !Sfx.Muted; Build(); });
            if (Sfx.Muted) Ui.Img(panel, "ui_pill", -390 * Ui.Dir, 984, 90, 12, UITheme.Danger).transform.localRotation = Quaternion.Euler(0, 0, 45);
        }

        /// <summary>The display can still be turning when the game opens.</summary>
        private void Update()
        {
            if (panel != null && Mathf.Abs(((RectTransform)transform).rect.width - width) > 1) Build();
        }

        /// <summary>The four characters, alive. The chosen one stands taller and waves.</summary>
        public static void Characters(Transform parent, float bottom, int current, Action<int> choose)
        {
            for (int i = 0; i < 4; i++)
            {
                int index = i;
                bool on = current == i;
                float x = (369 - i * 246) * Ui.Dir;
                Ui.Img(parent, "ui_card", x, bottom, 232, 268, on ? UITheme.Gold500 : UITheme.Line);
                Ui.Clickable(Ui.Img(parent, "ui_card", x, bottom, 218, 254, on ? UITheme.Gold200 : UITheme.Primary50), () => choose(index), false);
                var holder = Ui.Node(parent, "character", x, bottom - 127, 0, 0);
                var figure = LiveFigure.Bust(holder, Avatars[i], 0, 0, on ? 330 : 262);
                if (on) figure.Cheer();
            }
        }

        private void Heading(string key, float y)
        {
            Ui.Txt(panel, Localization.Get(key), 0, y, 800, 50, UITheme.Body, UITheme.InkMuted, Ui.Dir > 0 ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft, true);
        }

        private void Choice(string key, float y, int[] values, int current, Action<int> choose)
        {
            Heading(key, y);
            float w = (800f - 20f * (values.Length - 1)) / values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                int value = values[i];
                bool on = value == current;
                Ui.Btn(panel, value.ToString(), (400 - w / 2 - i * (w + 20)) * Ui.Dir, y - 88, w, 92, on ? UITheme.Gold500 : UITheme.SurfaceAlt,
                    () => { choose(value); Build(); }, null, .5f, .5f, on ? UITheme.Primary900 : UITheme.InkMuted);
            }
        }
    }
}
