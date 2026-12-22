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

        private RectTransform root;
        private GameObject screen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (Instance == null) new GameObject("App").AddComponent<App>();
        }

        private void Awake()
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;

            if (Camera.main == null) new GameObject("Camera", typeof(Camera), typeof(AudioListener)).tag = "MainCamera";
            Camera.main.clearFlags = CameraClearFlags.SolidColor;
            Camera.main.backgroundColor = UITheme.Bg;
            Sfx.Init(gameObject.AddComponent<AudioSource>());

            var canvasObject = new GameObject("Canvas", typeof(RectTransform));
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            canvasObject.AddComponent<GraphicRaycaster>();

            var events = new GameObject("EventSystem");
            events.transform.SetParent(transform, false);
            events.AddComponent<EventSystem>();
            events.AddComponent<StandaloneInputModule>();

            root = Ui.Fill(canvasObject.transform, "SafeArea");
            Rect safe = Screen.safeArea;
            if (Screen.width > 0 && Screen.height > 0)
            {
                root.anchorMin = new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height);
                root.anchorMax = new Vector2(safe.xMax / Screen.width, safe.yMax / Screen.height);
            }
        }

        private void Start() => ShowMenu();

        public void ShowMenu() => Open<MenuScreen>("Menu");
        public void ShowMatch() => Open<MatchScreen>("Match");

        private void Open<T>(string screenName) where T : MonoBehaviour
        {
            if (screen != null) Destroy(screen);
            var rt = Ui.Fill(root, screenName);
            screen = rt.gameObject;
            screen.AddComponent<T>();
        }
    }
}
