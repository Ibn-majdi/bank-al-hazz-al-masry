using System;
using UnityEngine;

namespace BankAlHazz.UI
{
    public class MenuScreen : MonoBehaviour
    {
        public static readonly string[] Avatars = { "avatar_03_alexandrian", "avatar_04_student", "avatar_01_businessman", "avatar_02_businesswoman" };
        private MatchSetup setup;

        private void Start()
        {
            setup = App.Instance.Setup;
            Build();
        }

        private void Build()
        {
            Ui.Clear(transform);
            Ui.Img(transform, "main_menu_bg", 0, 0, 1320, 2640);

            Ui.Btn(transform, Localization.Pick("English", "عربي"), 150, -80, 210, 76, UITheme.Surface, () =>
            {
                Localization.Current = Localization.Current == Language.Arabic ? Language.English : Language.Arabic;
                Build();
            }, null, 0, 1, UITheme.Primary700);
            Ui.IconBtn(transform, "icon_sound", -100, -80, 96, () => { Sfx.Muted = !Sfx.Muted; Build(); }, 1, 1);
            if (Sfx.Muted) Ui.Img(transform, "ui_pill", -100, -80, 90, 12, UITheme.Danger, 1, 1).transform.localRotation = Quaternion.Euler(0, 0, 45);

            Ui.Img(transform, "game_logo", 0, -270, 470, 395, null, .5f, 1);
            Ui.Txt(transform, Localization.Get("app_name"), 0, -349, 352, 70, Localization.Current == Language.Arabic ? 42 : 29, Color.white, TextAnchor.MiddleCenter, true, .5f, 1);
            Ui.Txt(transform, Localization.Get("subtitle"), 0, -492, 600, 80, UITheme.H2, UITheme.Primary900, TextAnchor.MiddleCenter, true, .5f, 1);

            Ui.Card(transform, 0, 505, 984, 810, null, .5f, 0);
            Characters(transform, 1080, setup.Avatar, i => { setup.Avatar = i; Build(); });
            Choice("opponents", 850, new[] { 1, 2, 3 }, setup.Opponents, v => setup.Opponents = v);
            Choice("board_size", 640, new[] { 28, 32, 40 }, setup.BoardSize, v => setup.BoardSize = v);
            Choice("match_time", 430, new[] { 15, 30, 45, 60 }, setup.Minutes, v => setup.Minutes = v);

            bool online = App.Instance.Service != null;
            Ui.Btn(transform, Localization.Get("start_match"), 190 * Ui.Dir, 200, 520, 128, UITheme.Primary600, () => App.Instance.ShowMatch(), "icon_dice", .5f, 0);
            Ui.Btn(transform, Localization.Get("online") + (online ? "" : " - " + Localization.Get("soon")), -275 * Ui.Dir, 200, 350, 116, online ? UITheme.Success : UITheme.SurfaceAlt,
                () => { if (online) App.Instance.ShowOnline(); }, null, .5f, 0, online ? Color.white : UITheme.InkMuted);
        }

        /// <summary>The four characters, alive. The chosen one stands taller and waves.</summary>
        public static void Characters(Transform parent, float bottom, int current, Action<int> choose)
        {
            for (int i = 0; i < 4; i++)
            {
                int index = i;
                bool on = current == i;
                float x = (369 - i * 246) * Ui.Dir;
                Ui.Img(parent, "ui_card", x, bottom, 232, 268, on ? UITheme.Gold500 : UITheme.Line, .5f, 0);
                Ui.Clickable(Ui.Img(parent, "ui_card", x, bottom, 218, 254, on ? UITheme.Gold200 : UITheme.Primary50, .5f, 0), () => choose(index), false);
                var holder = Ui.Node(parent, "character", x, bottom - 127, 0, 0, .5f, 0);
                var figure = LiveFigure.Bust(holder, Avatars[i], 0, 0, on ? 330 : 262);
                if (on) figure.Cheer();
            }
        }

        private void Heading(string key, float y)
        {
            Ui.Txt(transform, Localization.Get(key), 0, y, 880, 50, UITheme.Body, UITheme.InkMuted, Ui.Dir > 0 ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft, true, .5f, 0);
        }

        private void Choice(string key, float y, int[] values, int current, Action<int> choose)
        {
            Heading(key, y);
            float w = (880f - 20f * (values.Length - 1)) / values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                int value = values[i];
                bool on = value == current;
                Ui.Btn(transform, value.ToString(), (440 - w / 2 - i * (w + 20)) * Ui.Dir, y - 88, w, 92, on ? UITheme.Gold500 : UITheme.SurfaceAlt,
                    () => { choose(value); Build(); }, null, .5f, 0, on ? UITheme.Primary900 : UITheme.InkMuted);
            }
        }
    }
}
