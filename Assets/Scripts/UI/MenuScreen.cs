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

            Ui.Img(transform, "game_logo", 0, -330, 560, 470, null, .5f, 1);
            Ui.Txt(transform, Localization.Get("app_name"), 0, -424, 420, 80, Localization.Current == Language.Arabic ? 50 : 34, Color.white, TextAnchor.MiddleCenter, true, .5f, 1);
            Ui.Txt(transform, Localization.Get("subtitle"), 0, -590, 600, 80, UITheme.H2, UITheme.Primary900, TextAnchor.MiddleCenter, true, .5f, 1);

            Ui.Card(transform, 0, 660, 984, 1120, null, .5f, 0);
            Heading("your_character", 1160);
            for (int i = 0; i < 4; i++)
            {
                int index = i;
                float x = (345 - i * 230) * Ui.Dir;
                bool chosen = setup.Avatar == i;
                Ui.Img(transform, "ui_circle", x, 1010, 190, 190, chosen ? UITheme.Gold500 : UITheme.Line, .5f, 0);
                Ui.Clickable(Ui.Img(transform, "face_" + Avatars[i], x, 1010, 172, 172, null, .5f, 0), () => { setup.Avatar = index; Build(); });
            }
            Choice("opponents", 850, new[] { 1, 2, 3 }, setup.Opponents, v => setup.Opponents = v);
            Choice("board_size", 640, new[] { 28, 32, 40 }, setup.BoardSize, v => setup.BoardSize = v);
            Choice("match_time", 430, new[] { 15, 30, 45, 60 }, setup.Minutes, v => setup.Minutes = v);

            Ui.Btn(transform, Localization.Get("start_match"), 170 * Ui.Dir, 200, 560, 128, UITheme.Primary600, () => App.Instance.ShowMatch(), "icon_dice", .5f, 0);
            Ui.Btn(transform, Localization.Get("online") + " - " + Localization.Get("soon"), -290 * Ui.Dir, 200, 320, 104, UITheme.SurfaceAlt, () => { }, null, .5f, 0, UITheme.InkMuted);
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
