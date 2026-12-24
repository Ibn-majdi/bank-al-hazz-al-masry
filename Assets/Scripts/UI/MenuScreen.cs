using System;
using UnityEngine;

namespace BankAlHazz.UI
{
    public class MenuScreen : MonoBehaviour
    {
        public static readonly string[] Avatars = { "avatar_03_alexandrian", "avatar_04_student", "avatar_01_businessman", "avatar_02_businesswoman", "avatar_05_cairene" };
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
            Characters(Ui.Group(transform, "characters", side, 0, .93f, .5f, 0), 195, setup.Avatar, i => { setup.Avatar = Profile.Avatar = i; Build(); });
            Ui.Btn(transform, Localization.Get("wardrobe"), side, 412, 400, 80, UITheme.Success, () => App.Instance.ShowWardrobe(), null, .5f, 0);

            // What the player drives and the table they play on; both are changed in the store.
            Thing("your_vehicle", "pawn_" + Profile.Mine.Ride, 118, side + 384 * Ui.Dir, StoreShelf.Vehicles);
            // The game's own theme is a quiet pattern: its logo says more in a small circle.
            Thing("your_theme", Profile.Mine.Look == Account.CommonTheme ? "game_logo" : "theme_" + Profile.Mine.Look, 104, side - 384 * Ui.Dir, StoreShelf.Themes);

            // music on and off, apart from the other sounds
            Ui.Clickable(Ui.Img(transform, "ui_circle", side + 395 * Ui.Dir, 984, 96, 96, UITheme.Surface, .5f, 0), () => { Sfx.NoMusic = !Sfx.NoMusic; Build(); });
            Ui.Img(transform, "icon_music", side + 395 * Ui.Dir, 984, 62, 62, null, .5f, 0);
            if (Sfx.NoMusic || Sfx.Muted) Ui.Img(transform, "ui_pill", side + 395 * Ui.Dir, 984, 90, 12, UITheme.Danger, .5f, 0).transform.localRotation = Quaternion.Euler(0, 0, 45);

            // The other half: the choices and the way into a match.
            panel = Ui.Group(transform, "choices", -side, size.height / 2 - 540, 1, .5f, 0);
            Ui.Card(panel, 0, 478, 900, 836);
            Choice("opponents", 848, new[] { 1, 2, 3 }, setup.Opponents, v => setup.Opponents = v);
            Choice("board_size", 652, new[] { 28, 32, 40 }, setup.BoardSize, v => setup.BoardSize = v);
            Choice("match_time", 456, new[] { 15, 30, 45, 60 }, setup.Minutes, v => setup.Minutes = v);
            bool online = App.Instance.Service != null;
            Ui.Btn(panel, Localization.Get("start_match"), 218 * Ui.Dir, 164, 392, 128, UITheme.Primary600, () => App.Instance.ShowMatch(), "icon_dice");
            Ui.Btn(panel, Localization.Get("online") + (online ? "" : " - " + Localization.Get("soon")), -314 * Ui.Dir, 164, 216, 116, online ? UITheme.Success : UITheme.SurfaceAlt,
                () => { if (online) App.Instance.ShowOnline(); }, null, .5f, .5f, online ? Color.white : UITheme.InkMuted);

            Ui.Btn(panel, Localization.Get("training"), -92 * Ui.Dir, 164, 204, 116, UITheme.Gold500, () => App.Instance.ShowTraining(), null, .5f, .5f, UITheme.Primary900).gameObject.name = "training";

            Ui.Btn(panel, Localization.Get("store"), 78 * Ui.Dir, 984, 250, 88, UITheme.Gold500, () => App.Instance.ShowStore(StoreScreen.Shelf), "icon_shopping", .5f, .5f, UITheme.Primary900);
            if (Profile.Mine.GiftReady(Profile.Today)) Ui.Img(panel, "icon_gift", 78 * Ui.Dir - 112 * Ui.Dir, 1022, 62, 62);
            StoreScreen.Balance(panel, "icon_coin", Localization.Number(Profile.Mine.Coins), -172 * Ui.Dir, 984, 224);

            Ui.Btn(panel, Localization.Pick("English", "عربي"), 330 * Ui.Dir, 984, 220, 80, UITheme.Surface, () =>
            {
                Localization.Current = Localization.Current == Language.Arabic ? Language.English : Language.Arabic;
                Build();
            }, null, .5f, .5f, UITheme.Primary700);
            Ui.IconBtn(panel, "icon_sound", -390 * Ui.Dir, 984, 96, () => { Sfx.Muted = !Sfx.Muted; Build(); });
            if (Sfx.Muted) Ui.Img(panel, "ui_pill", -390 * Ui.Dir, 984, 90, 12, UITheme.Danger).transform.localRotation = Quaternion.Euler(0, 0, 45);
        }

        /// <summary>A round picture of something the player uses, with its name under it. Opens its shelf in the store.</summary>
        private void Thing(string key, string art, float size, float x, StoreShelf shelf)
        {
            const float y = 520;
            Ui.Img(transform, "ui_circle", x, y, 160, 160, UITheme.Gold500, .5f, 0);
            Ui.Clickable(Ui.Img(transform, "ui_circle", x, y, 147, 147, UITheme.Surface, .5f, 0), () => App.Instance.ShowStore(shelf), false);
            Ui.Img(transform, art, x, y, size, art == "game_logo" ? size * .824f : size, null, .5f, 0);
            Ui.Img(transform, "ui_pill", x, y - 84, 164, 48, UITheme.Primary700, .5f, 0);
            Ui.Txt(transform, Localization.Get(key), x, y - 83, 156, 50, 27, Color.white, TextAnchor.MiddleCenter, true, .5f, 0);
        }

        /// <summary>The display can still be turning when the game opens.</summary>
        private void Update()
        {
            if (panel != null && Mathf.Abs(((RectTransform)transform).rect.width - width) > 1) Build();
        }

        /// <summary>The characters, alive. The chosen one stands taller and waves.</summary>
        public static void Characters(Transform parent, float bottom, int current, Action<int> choose)
        {
            for (int i = 0; i < Avatars.Length; i++)
            {
                int index = i;
                bool on = current == i;
                float x = (392 - i * 196) * Ui.Dir;
                Ui.Img(parent, "ui_card", x, bottom, 188, 268, on ? UITheme.Gold500 : UITheme.Line);
                Ui.Clickable(Ui.Img(parent, "ui_card", x, bottom, 174, 254, on ? UITheme.Gold200 : UITheme.Primary50), () => choose(index), false);
                var holder = Ui.Node(parent, "character", x, bottom - 127, 0, 0);
                var figure = LiveFigure.Bust(holder, Avatars[i], 0, 0, on ? 318 : 250, 560, Profile.Outfit(Avatars[i]));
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
