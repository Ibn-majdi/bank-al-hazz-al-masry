using System;
using UnityEngine;

namespace BankAlHazz.UI
{
    /// <summary>
    /// Playing with friends: type a name, create a room or join one with its
    /// code, wait for the others, and start. Also the way back into a room after
    /// the app was closed.
    /// </summary>
    public class OnlineScreen : MonoBehaviour
    {
        private const string NameKey = "name", RoomKey = "room";

        private string playerName, code = "", problem, typing;
        private bool busy;
        private TouchScreenKeyboard keyboard;
        private float sinceClosed;
        private string drawn = "";
        private float copiedLeft, width;
        private RectTransform first, second; // the two halves, on the reading side and across from it

        private void Start()
        {
            playerName = PlayerPrefs.GetString(NameKey, "");
            Build();
        }

        private static RoomSession Room { get { return App.Instance.Room; } set { App.Instance.Room = value; } }

        private void Update()
        {
            if (keyboard != null) ReadKeyboard();
            if (copiedLeft > 0 && (copiedLeft -= Time.deltaTime) <= 0) Build();
            // The display can still be turning when the screen opens.
            if (first != null && Mathf.Abs(((RectTransform)transform).rect.width - width) > 1) Build();
            if (Room == null) return;
            if (Room.Closed) { Forget(); problem = "e_closed"; Build(); return; }
            if (!Room.MatchWaiting && Profile.Mine.Tickets == 0) { Room.Leave(); Forget(); problem = "need_ticket"; Build(); return; }
            if (Room.MatchWaiting) { Room.OpenMatch(); App.Instance.Play(Room); return; }
            if (Look() != drawn) Build();
        }

        /// <summary>Everything the room screen shows, to redraw it only when something changed.</summary>
        private static string Look()
        {
            string s = Room.IsHost + "|" + Room.BoardSize + "|" + Room.Minutes + "|" + Room.Computers + "|" + Room.Problem + "|" + Room.Starting;
            foreach (var m in Room.Members) s += "|" + m.Id + m["name"] + m["avatar"] + m["look"] + Room.IsHostId(m.Id);
            return s;
        }

        private void Build()
        {
            Ui.Clear(transform);
            Ui.Harbour(transform);
            var size = ((RectTransform)transform).rect;
            width = size.width;
            float side = Mathf.Clamp(width / 4, 475, 560) * Ui.Dir, foot = size.height / 2 - 535;
            first = Ui.Group(transform, "first", side, foot, .93f, .5f, 0);
            second = Ui.Group(transform, "second", -side, foot, .93f, .5f, 0);
            var away = Room == null ? first : second;
            float wide = Room == null ? 240 : 340;
            Ui.Btn(away, Localization.Get(Room == null ? "back" : "leave_room"), (480 - wide / 2) * (Room == null ? Ui.Dir : -Ui.Dir), 1080, wide, 88, UITheme.Surface, Back, null, .5f, .5f, UITheme.Primary700);
            if (Room == null) Entrance(); else Waiting();
        }

        private void Back()
        {
            if (Room == null) { App.Instance.ShowMenu(); return; }
            Room.Leave();
            Forget();
            Build();
        }

        private static void Forget()
        {
            Room = null;
            PlayerPrefs.DeleteKey(RoomKey);
            PlayerPrefs.Save();
        }

        // ---- the entrance ----------------------------------------------------------

        private static TextAnchor Lead => Ui.Dir > 0 ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;

        private void Entrance()
        {
            Ui.Card(first, 0, 790, 960, 290, UITheme.Primary600);
            Ui.Txt(first, Localization.Get("online"), 0, 850, 900, 100, UITheme.H1, Color.white, TextAnchor.MiddleCenter, true);
            Ui.Txt(first, Localization.Get("online_hint"), 0, 730, 860, 100, UITheme.Body, UITheme.Primary50, TextAnchor.MiddleCenter, true);
            MenuScreen.Characters(first, 330, App.Instance.Setup.Avatar, i =>
            {
                App.Instance.Setup.Avatar = i;
                Profile.Avatar = i;
                Build();
            });

            // the way to more tickets
            StoreScreen.Balance(first, "icon_ticket", Profile.Mine.Tickets.ToString(), 150 * Ui.Dir, 1000, 230);
            Ui.Btn(first, Localization.Get("store"), -130 * Ui.Dir, 1000, 280, 88, UITheme.Gold500, () => App.Instance.ShowStore(StoreShelf.Tickets), "icon_shopping", .5f, .5f, UITheme.Primary900);

            string last = PlayerPrefs.GetString(RoomKey, "");
            Ui.Card(second, 0, 545, 984, 890, null);
            Ui.Txt(second, Localization.Get("your_name"), 0, 938, 880, 50, UITheme.Body, UITheme.InkMuted, Lead, true);
            Field(850, playerName, "no_name", "name");
            Ui.Btn(second, Localization.Get(busy ? "connecting" : "create_room"), 0, 700, 880, 128, UITheme.Primary600, () => Enter(done => RoomSession.Create(App.Instance.Service, Profile.Seat(playerName, Avatar), done)), "icon_house");
            Ui.Txt(second, Localization.Get("or"), 0, 598, 200, 50, UITheme.Body, UITheme.InkMuted, TextAnchor.MiddleCenter, true);
            Field(500, code, "type_code", "code");
            Ui.Btn(second, Localization.Get("join"), 0, 360, 880, 120, code.Length >= 6 ? UITheme.Success : UITheme.InkMuted, () =>
            {
                if (code.Length >= 6) Enter(done => RoomSession.Join(App.Instance.Service, code, Profile.Seat(playerName, Avatar), done));
                else Type("code");
            }, "icon_key");
            if (last != "")
                Ui.Btn(second, Localization.Get("return_match"), 0, 200, 880, 96, UITheme.SurfaceAlt, () => Enter(done => RoomSession.Return(App.Instance.Service, last, done), false), null, .5f, .5f, UITheme.Primary700);
            if (problem == null) return;
            Ui.Img(second, "ui_pill", 0, 55, 940, 84, UITheme.Danger);
            Ui.Txt(second, Localization.Get(problem), 0, 57, 880, 84, UITheme.Body, Color.white, TextAnchor.MiddleCenter, true);
        }

        private static string Avatar => MenuScreen.Avatars[App.Instance.Setup.Avatar];

        private void Field(float y, string value, string hint, string what)
        {
            Ui.Img(second, "ui_pill", 0, y, 880, 108, UITheme.Line);
            Ui.Clickable(Ui.Img(second, "ui_pill", 0, y, 872, 100, UITheme.Bg), () => Type(what), false);
            bool empty = value == "";
            Ui.Txt(second, empty ? Localization.Get(hint) : value, 0, y + 2, 800, 100, empty ? UITheme.Body : UITheme.H3 + 4, empty ? UITheme.InkMuted : UITheme.Primary900, TextAnchor.MiddleCenter, !empty);
        }

        // The phone's own keyboard has its own text box, which writes Arabic correctly.
        private void Type(string what)
        {
            typing = what;
            problem = null;
            sinceClosed = 0;
            keyboard = TouchScreenKeyboard.Open(what == "name" ? playerName : code,
                what == "name" ? TouchScreenKeyboardType.Default : TouchScreenKeyboardType.ASCIICapable, false, false, false, false, "", what == "name" ? PlayerName.MaxLength : 8);
        }

        private void ReadKeyboard()
        {
            string text = typing == "name" ? PlayerName.Clean(keyboard.text) : RoomSession.CleanCode(keyboard.text);
            bool open = keyboard.status == TouchScreenKeyboard.Status.Visible;
            // The last letter can arrive just after the keyboard closes.
            sinceClosed = open ? 0 : sinceClosed + Time.deltaTime;
            if (sinceClosed > 1) keyboard = null;
            if (text == (typing == "name" ? playerName : code)) return;
            if (typing == "name") { playerName = text; PlayerPrefs.SetString(NameKey, text); PlayerPrefs.Save(); }
            else code = text;
            Build();
        }

        private void Enter(Action<Action<RoomSession, string>> how, bool needsTicket = true)
        {
            if (busy) return;
            if (needsTicket && Profile.Mine.Tickets == 0) { problem = "need_ticket"; Build(); return; }
            if (playerName == "") { problem = "need_name"; Build(); return; }
            busy = true;
            problem = null;
            Build();
            how((room, error) =>
            {
                if (this == null) { room?.Leave(); return; } // the screen was closed meanwhile
                busy = false;
                problem = error;
                if (room != null)
                {
                    Room = room;
                    PlayerPrefs.SetString(RoomKey, room.LobbyId);
                }
                else if (error == "e_closed" || error == "e_not_found") PlayerPrefs.DeleteKey(RoomKey);
                PlayerPrefs.Save();
                Build();
            });
        }

        // ---- the room -----------------------------------------------------------------------

        private void Waiting()
        {
            drawn = Look();
            bool host = Room.IsHost;

            Ui.Card(first, 0, 950, 984, 300, UITheme.Primary600, .5f, .5f);
            Ui.Txt(first, Localization.Get("room_code"), 0, 1060, 800, 50, UITheme.Body, UITheme.Primary50, TextAnchor.MiddleCenter, true, .5f, .5f);
            Ui.Txt(first, string.Join(" ", Array.ConvertAll(Room.Code.ToCharArray(), c => c.ToString())), 0, 982, 900, 110, 84, Color.white, TextAnchor.MiddleCenter, true, .5f, .5f);
            Ui.Btn(first, Localization.Get("share"), 160 * Ui.Dir, 868, 520, 96, UITheme.Gold500, () => Device.Share(Localization.Format("share_text", Room.Code)), null, .5f, .5f, UITheme.Primary900);
            Ui.Btn(first, Localization.Get(copiedLeft > 0 ? "copied" : "copy"), -290 * Ui.Dir, 868, 320, 96, UITheme.Surface, () => { GUIUtility.systemCopyBuffer = Room.Code; copiedLeft = 1.5f; Build(); }, null, .5f, .5f, UITheme.Primary700);

            Ui.Card(first, 0, 468, 984, 612, null, .5f, .5f);
            Ui.Txt(first, Localization.Get("players"), 0, 728, 880, 50, UITheme.Body, UITheme.InkMuted, Lead, true, .5f, .5f);
            int people = Room.Members.Count, computers = Room.Computers;
            for (int i = 0; i < GameConfig.MaxPlayingSeats; i++) Seat(i, 640 - i * 122, people, computers);

            Ui.Card(second, 0, 510, 984, 770, null);
            if (host)
            {
                Choice("board_size", 835, new[] { 28, 32, 40 }, Room.BoardSize, v => Room.Set("size", v));
                Choice("match_time", 650, new[] { 15, 30, 45, 60 }, Room.Minutes, v => Room.Set("minutes", v));
                int most = GameConfig.MaxPlayingSeats - people;
                var numbers = new int[most + 1];
                for (int i = 0; i <= most; i++) numbers[i] = i;
                Choice("computers", 465, numbers, computers, v => Room.Set("ai", v));
                bool ready = Room.CanStart;
                Ui.Btn(second, Localization.Get(Room.Starting ? "connecting" : ready ? "start_match" : "need_two"), 0, 230, 880, 120, ready ? UITheme.Success : UITheme.InkMuted, () => Room.StartMatch(), ready ? "icon_dice" : null);
            }
            else
            {
                Ui.Txt(second, Localization.Get("settings"), 0, 780, 880, 50, UITheme.Body, UITheme.InkMuted, Lead, true);
                Fact("board_size", Room.BoardSize, 690);
                Fact("match_time", Room.Minutes, 600);
                Fact("computers", computers, 510);
                Ui.Img(second, "ui_pill", 0, 300, 880, 110, UITheme.Primary50);
                Ui.Txt(second, Localization.Get("wait_start"), 0, 302, 820, 100, UITheme.H3, UITheme.Primary700, TextAnchor.MiddleCenter, true);
            }
            if (Room.Problem != null)
            {
                Ui.Img(second, "ui_pill", 0, 75, 940, 84, UITheme.Danger);
                Ui.Txt(second, Localization.Get(Room.Problem), 0, 77, 880, 84, UITheme.Body, Color.white, TextAnchor.MiddleCenter, true);
            }
        }

        private void Seat(int i, float y, int people, int computers)
        {
            int d = Ui.Dir;
            var m = i < people ? Room.Members[i] : null;
            bool me = m != null && m.Id == Room.MyId, computer = m == null && i < people + computers;
            Ui.Img(first, "ui_card", 0, y, 920, 112, me ? UITheme.Gold200 : UITheme.SurfaceAlt);
            string face = m == null ? "" : Array.IndexOf(MenuScreen.Avatars, m["avatar"]) >= 0 ? m["avatar"] : MenuScreen.Avatars[0];
            Ui.Img(first, "ui_circle", 385 * d, y, 98, 98, m != null || computer ? UITheme.Players[i] : UITheme.Line);
            if (m != null) LiveFace.Make(first, face, 385 * d, y, 88, m["look"]);
            else if (computer) Ui.Img(first, "icon_dice", 385 * d, y, 62, 62, null);
            string name = m != null ? (m["name"] == "" ? Localization.Get("player") : m["name"]) + (me ? " (" + Localization.Get("you") + ")" : "") : Localization.Get(computer ? "computer" : "empty_seat");
            Ui.Txt(first, name, 60 * d, y + 2, 500, 80, UITheme.H3 - 2, m != null ? UITheme.Ink : UITheme.InkMuted, Lead, m != null);
            if (m == null || !Room.IsHostId(m.Id)) return;
            Ui.Img(first, "ui_pill", -330 * d, y, 210, 60, UITheme.Primary600);
            Ui.Txt(first, Localization.Get("host_tag"), -330 * d, y + 1, 190, 60, UITheme.Caption + 2, Color.white, TextAnchor.MiddleCenter, true);
        }

        private void Fact(string key, int value, float y)
        {
            Ui.Txt(second, Localization.Get(key), 0, y, 860, 60, UITheme.Body, UITheme.Ink, Lead, false);
            Ui.Txt(second, value.ToString(), 0, y, 860, 60, UITheme.H3, UITheme.Primary600, Ui.Dir > 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight, true);
        }

        private void Choice(string key, float y, int[] values, int current, Action<int> choose)
        {
            Ui.Txt(second, Localization.Get(key), 0, y, 880, 50, UITheme.Body, UITheme.InkMuted, Lead, true);
            float w = (880f - 20f * (values.Length - 1)) / values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                int value = values[i];
                bool on = value == current;
                Ui.Btn(second, value.ToString(), (440 - w / 2 - i * (w + 20)) * Ui.Dir, y - 80, w, 84, on ? UITheme.Gold500 : UITheme.SurfaceAlt, () => choose(value), null, .5f, .5f, on ? UITheme.Primary900 : UITheme.InkMuted);
            }
        }
    }

    public static class Device
    {
        /// <summary>
        /// The whole display for the game: Android's bars hidden, and the picture behind the
        /// camera hole. Unity hides the bars when it opens, but not always, so ask again here.
        /// For the hole Unity asks for a mode that only Android 11 and
        /// later know; Android 9 and 10 need the older one, and Huawei phones their own
        /// flag as well. Without it these phones leave a black bar beside the camera.
        /// </summary>
        public static void FullScreen()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            int version;
            using (var build = new AndroidJavaClass("android.os.Build$VERSION")) version = build.GetStatic<int>("SDK_INT");
            if (version < 26) return;
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            {
                var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
                {
                    try
                    {
                        if (version >= 30)
                        {
                            using (var window = activity.Call<AndroidJavaObject>("getWindow"))
                            using (var bars = window.Call<AndroidJavaObject>("getInsetsController"))
                            using (var kinds = new AndroidJavaClass("android.view.WindowInsets$Type"))
                            {
                                if (bars == null) return;
                                bars.Call("setSystemBarsBehavior", 2); // a swipe shows them for a moment
                                // Seen once: Android kept its bar over the game though it was asked to
                                // hide it. Asking for the same thing again does nothing, so change it first.
                                using (var decor = window.Call<AndroidJavaObject>("getDecorView"))
                                using (var insets = decor.Call<AndroidJavaObject>("getRootWindowInsets"))
                                    if (insets != null && insets.Call<bool>("isVisible", kinds.CallStatic<int>("statusBars")))
                                        bars.Call("show", kinds.CallStatic<int>("systemBars"));
                                bars.Call("hide", kinds.CallStatic<int>("systemBars"));
                            }
                            return;
                        }
                        using (var window = activity.Call<AndroidJavaObject>("getWindow"))
                        using (var look = window.Call<AndroidJavaObject>("getAttributes"))
                        {
                            if (version >= 28) look.Set("layoutInDisplayCutoutMode", 1); // short edges
                            try
                            {
                                using (var huawei = new AndroidJavaObject("com.huawei.android.view.LayoutParamsEx", look))
                                    huawei.Call("addHwFlags", 0x00010000);
                            }
                            catch (Exception) { } // not a Huawei phone
                            window.Call("setAttributes", look);
                            // full screen, both bars hidden, and laid out under them
                            using (var decor = window.Call<AndroidJavaObject>("getDecorView"))
                                decor.Call("setSystemUiVisibility", 4096 | 1024 | 512 | 256 | 4 | 2);
                        }
                    }
                    catch (Exception e) { Debug.LogWarning("Full screen: " + e.Message); }
                    finally { activity.Dispose(); }
                }));
            }
#endif
        }

        /// <summary>Android's own "send to" list: WhatsApp, Messenger and the rest.</summary>
        public static void Share(string text)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            using (var intentClass = new AndroidJavaClass("android.content.Intent"))
            using (var intent = new AndroidJavaObject("android.content.Intent", "android.intent.action.SEND"))
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            {
                intent.Call<AndroidJavaObject>("setType", "text/plain").Dispose();
                intent.Call<AndroidJavaObject>("putExtra", "android.intent.extra.TEXT", text).Dispose();
                using (var chooser = intentClass.CallStatic<AndroidJavaObject>("createChooser", intent, null))
                    activity.Call("startActivity", chooser);
            }
#else
            GUIUtility.systemCopyBuffer = text;
#endif
        }
    }
}
