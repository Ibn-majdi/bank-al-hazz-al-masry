using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BankAlHazz.UI
{
    public class MatchSetup
    {
        public int Opponents = 1, BoardSize = 40, Minutes = 30, Avatar = 0;
    }

    /// <summary>
    /// Starts the game. Nothing is wired in the scene: this builds the camera,
    /// canvas and screens itself as soon as any scene has loaded.
    /// </summary>
    public class App : MonoBehaviour
    {
        public static App Instance { get; private set; }
        public readonly MatchSetup Setup = new MatchSetup();

        /// <summary>The online service, or null while the game has no project id for it.</summary>
        public ILobbyService Service;
        /// <summary>The room this phone is in, or null.</summary>
        public RoomSession Room;

        private RectTransform root;
        /// <summary>The part of the display that is clear of the camera hole.</summary>
        public RectTransform SafeArea => root;
        private Rect fitted;
        private GameObject screen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (Instance == null) new GameObject("App").AddComponent<App>();
        }

        private void Awake()
        {
            Instance = this;
            Setup.Avatar = Profile.Avatar;
            DontDestroyOnLoad(gameObject);
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;

            if (Camera.main == null) new GameObject("Camera", typeof(Camera), typeof(AudioListener)).tag = "MainCamera";
            Camera.main.clearFlags = CameraClearFlags.SolidColor;
            Camera.main.backgroundColor = UITheme.Bg;
            // The scene has a camera but nothing that listens: without this the game is silent.
            if (Camera.main.GetComponent<AudioListener>() == null) Camera.main.gameObject.AddComponent<AudioListener>();
            Sfx.Init(gameObject);
            Device.FullScreen();

            var canvasObject = new GameObject("Canvas", typeof(RectTransform));
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            canvasObject.AddComponent<GraphicRaycaster>();

            if (OnlineConfig.Ready) Service = new UnityLobby(this);

            var events = new GameObject("EventSystem");
            events.transform.SetParent(transform, false);
            events.AddComponent<EventSystem>();
            events.AddComponent<StandaloneInputModule>();

            root = Ui.Fill(canvasObject.transform, "SafeArea");
            FitScreen();
        }

        /// <summary>Keep the content clear of the camera hole; backgrounds go behind it.</summary>
        private void FitScreen()
        {
            Rect safe = fitted = Screen.safeArea;
            if (Screen.width > 0 && Screen.height > 0)
            {
                root.anchorMin = new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height);
                root.anchorMax = new Vector2(safe.xMax / Screen.width, safe.yMax / Screen.height);
            }
        }

        private void Start() => ShowMenu();

        public void ShowMenu() { Open<MenuScreen>("Menu"); Sfx.Music("music_menu"); }
        public void ShowOnline() { Open<OnlineScreen>("Online"); Sfx.Music("music_menu"); }

        /// <summary>Dress the chosen character.</summary>
        public void ShowWardrobe() => Open<WardrobeScreen>("Wardrobe");

        /// <summary>The store, and back to the screen it was opened from.</summary>
        public void ShowStore(StoreShelf shelf)
        {
            Action back = screen != null && screen.GetComponent<OnlineScreen>() != null ? ShowOnline : (Action)ShowMenu;
            StoreScreen.Shelf = shelf;
            Open<StoreScreen>("Store").Back = back;
        }

        /// <summary>Android puts its bars back after another app was in front.</summary>
        private void OnApplicationFocus(bool on) { if (on) Device.FullScreen(); }

        /// <summary>A match against the computer with the choices of the menu.</summary>
        public void ShowMatch()
        {
            var plan = new MatchPlan { BoardSize = Setup.BoardSize, Minutes = Setup.Minutes, Seed = MatchAction.NewSeed() };
            plan.Seats.Add(Profile.Seat("", MenuScreen.Avatars[Setup.Avatar]));
            for (int i = 1; i <= Setup.Opponents; i++)
                plan.Seats.Add(new SeatPlan { IsAI = true, Avatar = MenuScreen.Avatars[(Setup.Avatar + i) % MenuScreen.Avatars.Length], Vehicle = Account.ComputerVehicle(plan.Seats) });
            Play(new LocalLink(plan));
        }

        /// <summary>The lesson, then free practice. It costs nothing and earns nothing.</summary>
        public void ShowTraining()
        {
            var plan = new MatchPlan { BoardSize = Training.BoardSize, Minutes = Training.Minutes, Seed = Training.Seed };
            var mine = Profile.Seat("", MenuScreen.Avatars[Setup.Avatar]);
            mine.Cards = "";
            plan.Seats.Add(mine);
            plan.Seats.Add(new SeatPlan { IsAI = true, Avatar = MenuScreen.Avatars[(Setup.Avatar + 1) % MenuScreen.Avatars.Length], Vehicle = Account.ComputerVehicle(plan.Seats) });
            Play(new TrainingLink(plan));
        }

        public void Play(IMatchLink link)
        {
            if (!(link is TrainingLink)) Profile.Enter(link);
            Open<MatchScreen>("Match").Link = link;
            Sfx.Music("music_match");
        }

        /// <summary>Build the match again from its first decision.</summary>
        public void Replay(MatchScreen old)
        {
            old.Link.Rewind();
            var parent = old.transform.parent;
            bool shown = screen == old.gameObject;
            Destroy(old.gameObject);
            var rt = Ui.Fill(parent, "Match");
            rt.gameObject.AddComponent<MatchScreen>().Link = old.Link;
            if (shown) screen = rt.gameObject;
        }

        public void AfterMatch(IMatchLink link)
        {
            var session = link as RoomSession;
            if (session == null) { ShowMatch(); return; }
            session.CloseMatch();
            // the next match needs a ticket too, and the cards that are left
            session.ShowMe(Profile.Seat("", ""));
            ShowOnline();
        }

        private void Update()
        {
            Rect safe = Screen.safeArea;
            if (safe.x != fitted.x || safe.y != fitted.y || safe.height != fitted.height || safe.width != fitted.width) FitScreen();
            Room?.Tick(Time.deltaTime);
            // A message from the system can bring the clock and battery back over the game.
            if ((untilTidy -= Time.deltaTime) > 0) return;
            untilTidy = 2;
            if (!TouchScreenKeyboard.visible) Device.FullScreen();
        }

        private float untilTidy;

        private T Open<T>(string screenName) where T : MonoBehaviour
        {
            if (screen != null) { Destroy(screen); Device.FullScreen(); }
            var rt = Ui.Fill(root, screenName);
            screen = rt.gameObject;
            return screen.AddComponent<T>();
        }
    }
}
