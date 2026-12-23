using System;
using UnityEngine;

namespace BankAlHazz.UI
{
    /// <summary>A helper card with its name on the plate. The picture is 440 x 480.</summary>
    public static class PowerCardView
    {
        public static string NameOf(char card) => Localization.Get("card_" + card);
        public static string About(char card) => Localization.Get("card_" + card + "_about");

        public static RectTransform Make(Transform parent, char card, float x, float y, float width, bool faded = false)
        {
            float k = width / 440;
            var root = Ui.Node(parent, "power-card", x, y, width, 480 * k);
            Ui.Img(root, "ui_shadow", 0, -8 * k, width + 50 * k, 530 * k, new Color(.02f, .05f, .2f, .35f));
            Ui.Img(root, "power_" + card, 0, 0, width, 480 * k, faded ? new Color(.72f, .76f, .84f) : Color.white);
            Ui.Txt(root, NameOf(card), 0, -183 * k, 384 * k, 70 * k, 42 * k, Color.white, TextAnchor.MiddleCenter, true);
            return root;
        }
    }
}
