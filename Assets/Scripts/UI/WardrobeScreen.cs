using UnityEngine;
using UnityEngine.UI;

namespace BankAlHazz.UI
{
    /// <summary>
    /// The player's own character: which one, the colours of the clothes and hair,
    /// and glasses. Every change shows at once and is kept.
    /// </summary>
    public class WardrobeScreen : MonoBehaviour
    {
        private static readonly Mood[] Moods = { Mood.Joy, Mood.Proud, Mood.Gloat, Mood.Sad, Mood.Angry };
        private RectTransform panel, stand;
        private LiveFigure figure;
        private float width;
        private int moodTurn;

        private static string Avatar => MenuScreen.Avatars[App.Instance.Setup.Avatar];

        private void Start() => Build();

        private void Update()
        {
            if (panel != null && Mathf.Abs(((RectTransform)transform).rect.width - width) > 1) Build();
        }

        private void Build()
        {
            Ui.Clear(transform);
            Ui.Harbour(transform);
            var size = ((RectTransform)transform).rect;
            width = size.width;
            float side = Mathf.Clamp(width / 4, 475, 560) * Ui.Dir;
            int d = Ui.Dir;

            // the character from head to feet; a press shows the next feeling
            Ui.Img(transform, "ui_glow", side, size.height / 2, 900, 1000, new Color(1, 1, 1, .85f), .5f, 0);
            Ui.Img(transform, "ui_circle", side, 78, 420, 62, new Color(.05f, .09f, .2f, .22f), .5f, 0).preserveAspect = false;
            var touch = Ui.Img(transform, "ui_tile", side, 520, 560, 900, new Color(1, 1, 1, 0), .5f, 0);
            Ui.Clickable(touch, () => figure.Feel(Moods[moodTurn++ % Moods.Length], 2.6f), false);
            stand = Ui.Node(transform, "stand", side, 74, 0, 0, .5f, 0);

            panel = Ui.Group(transform, "wardrobe", -side, size.height / 2 - 540, 1, .5f, 0);
            Ui.Card(panel, 0, 540, 920, 1020);
            Ui.Txt(panel, Localization.Get("wardrobe"), 0, 990, 860, 80, UITheme.H2, UITheme.Primary700, TextAnchor.MiddleCenter, true);
            for (int i = 0; i < MenuScreen.Avatars.Length; i++)
            {
                int index = i;
                bool on = App.Instance.Setup.Avatar == i;
                float x = (344 - i * 172) * d;
                Ui.Clickable(Ui.Img(panel, "ui_circle", x, 868, 148, 148, on ? UITheme.Gold500 : UITheme.Line), () => { App.Instance.Setup.Avatar = Profile.Avatar = index; Build(); }, false);
                LiveFace.Make(panel, MenuScreen.Avatars[i], x, 868, 130, Profile.Outfit(MenuScreen.Avatars[i]));
            }
            Row("wear_top", Wardrobe.Top, 742);
            Row("wear_bottom", Wardrobe.Bottom, 592);
            Row(App.Instance.Setup.Avatar == 0 ? "wear_cap" : App.Instance.Setup.Avatar == 1 ? "wear_bag" : App.Instance.Setup.Avatar == 4 ? "wear_scarf" : "wear_hair", Wardrobe.Hair, 442);
            GlassesRow(292);
            Ui.Btn(panel, Localization.Get("done"), 215 * d, 92, 400, 104, UITheme.Success, () => App.Instance.ShowMenu());
            Ui.Btn(panel, Localization.Get("surprise"), -215 * d, 92, 400, 104, UITheme.Gold500, () =>
            {
                string o = Wardrobe.Plain;
                for (int i = 0; i < 4; i++) o = Wardrobe.With(o, i, Random.Range(0, Wardrobe.Choices(i) + 1));
                Wear(o);
            }, "icon_dice", .5f, .5f, UITheme.Primary900);
            Dress();
        }

        private void Dress()
        {
            Ui.Clear(stand);
            // the two women are drawn shorter in the same frame height
            figure = LiveFigure.Bust(stand, Avatar, 0, 0, 900, 1024, Profile.Outfit(Avatar));
        }

        private void Wear(string outfit)
        {
            Profile.Dress(Avatar, outfit);
            Build();
        }

        private void Heading(string key, float y) =>
            Ui.Txt(panel, Localization.Get(key), 0, y, 820, 46, UITheme.Body, UITheme.InkMuted, Ui.Dir > 0 ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft, true);

        /// <summary>One round button; the chosen one has a gold ring.</summary>
        private Image Spot(int part, int choice, float x, float y)
        {
            string outfit = Profile.Outfit(Avatar);
            bool on = Wardrobe.Choice(outfit, part) == choice;
            Ui.Img(panel, "ui_circle", x, y, 88, 88, on ? UITheme.Gold500 : UITheme.Line);
            var face = Ui.Img(panel, "ui_circle", x, y, on ? 70 : 80, on ? 70 : 80, part < 3 && choice > 0 ? UITheme.Wear(part, choice) : UITheme.Surface);
            Ui.Clickable(face, () => Wear(Wardrobe.With(outfit, part, choice)));
            return face;
        }

        /// <summary>A red line through a round button: without.</summary>
        private void None(float x, float y) =>
            Ui.Img(panel, "ui_pill", x, y, 62, 9, UITheme.Danger).transform.localRotation = Quaternion.Euler(0, 0, 45);

        private void Row(string key, int part, float y)
        {
            Heading(key, y);
            for (int i = 0; i <= Wardrobe.Colours; i++)
            {
                float x = (376 - i * 94) * Ui.Dir;
                Spot(part, i, x, y - 72);
                if (i == 0) None(x, y - 72);
            }
        }

        private void GlassesRow(float y)
        {
            Heading("wear_glasses", y);
            for (int i = 0; i <= Wardrobe.GlassesKinds; i++)
            {
                float x = (376 - i * 94) * Ui.Dir;
                Spot(Wardrobe.Glasses, i, x, y - 72);
                if (i == 0) None(x, y - 72);
                else Ui.Img(panel, "icon_glasses" + i, x, y - 72, 58, 58);
            }
        }
    }
}
