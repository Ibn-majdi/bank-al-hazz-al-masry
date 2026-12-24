using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace BankAlHazz.UI
{
    /// <summary>
    /// Plays one match, solo or online. Every choice in it is a decision that
    /// comes from Link; the rules carry it out instantly and this replays the
    /// resulting events with motion.
    /// </summary>
    public class MatchScreen : MonoBehaviour
    {
        private const float Edge = 24, BarHeight = 104, MainWidth = 410, CardWidth = 350, CardHeight = 114;
        private const int NewsKept = 100;

        /// <summary>Set before Start.</summary>
        public IMatchLink Link;

        private Dice dice;
        private GameManager game;
        private Board board;
        private Bank bank;
        private Auction auction;
        private AIManager ai;
        private List<Player> seats;
        private Player me;

        private BoardView boardView;
        private SceneView room;
        private Dialogs dialogs;
        private RectTransform panel, feed, sheet, notice, powers, bubbles, phrases;
        private CanvasGroup chatButton;
        private readonly Dictionary<Player, LiveFace> faces = new Dictionary<Player, LiveFace>();
        private readonly Dictionary<Player, GameObject> grilles = new Dictionary<Player, GameObject>();
        private readonly HashSet<Player> jailed = new HashSet<Player>(); // as shown, which can be a moment behind the rules
        private CanvasGroup boardGroup, roomGroup;
        private Text timer;
        private GameObject mutedMark, noMusicMark;
        private class NewsItem { public Player Who; public string Brief, Text, Amount; public Color Colour; }
        private readonly List<NewsItem> news = new List<NewsItem>();
        private readonly HashSet<Player> away = new HashSet<Player>();
        private readonly Dictionary<Player, Text> cashTexts = new Dictionary<Player, Text>(), cityTexts = new Dictionary<Player, Text>();
        private readonly Dictionary<Player, GameObject> cityIcons = new Dictionary<Player, GameObject>();
        private readonly Dictionary<Player, RectTransform> effects = new Dictionary<Player, RectTransform>();
        private readonly Dictionary<Player, Image> frames = new Dictionary<Player, Image>();
        private readonly Dictionary<Player, int> shownCash = new Dictionary<Player, int>();
        private bool onBoard, canManage;
        private string choice;

        private Training training; // null in a real match
        private Coach coach;

        private void Start()
        {
            var lesson = Link as TrainingLink;
            if (lesson != null) training = lesson.Training;
            StartGame();
            BuildScreen();
            StartCoroutine(Run(Play()));
        }

        /// <summary>
        /// Runs nested steps without losing a frame between them, so that a phone
        /// can catch up with a whole match at once.
        /// </summary>
        private static IEnumerator Run(IEnumerator first)
        {
            var steps = new Stack<IEnumerator>();
            steps.Push(first);
            while (steps.Count > 0)
            {
                if (!steps.Peek().MoveNext()) { steps.Pop(); continue; }
                var inner = steps.Peek().Current as IEnumerator;
                if (inner != null) steps.Push(inner);
                else yield return null;
            }
        }

        private void OnDestroy() => Ui.Fast = false;

        private void StartGame()
        {
            var plan = Link.Plan;
            board = gameObject.AddComponent<Board>();
            bank = gameObject.AddComponent<Bank>();
            auction = gameObject.AddComponent<Auction>();
            game = gameObject.AddComponent<GameManager>();
            game.Initialize(board, bank, dice = gameObject.AddComponent<Dice>(), gameObject.AddComponent<LuckDeck>(),
                gameObject.AddComponent<CourtDeck>(), auction, gameObject.AddComponent<Trade>());
            game.ExternalTurnControl = true;
            ai = gameObject.AddComponent<AIManager>();
            ai.Initialize(game, board, bank);

            seats = new List<Player>();
            int computers = plan.Seats.Count(x => x.IsAI), computer = 0;
            for (int i = 0; i < plan.Seats.Count; i++)
            {
                var seat = plan.Seats[i];
                var p = gameObject.AddComponent<Player>();
                p.SeatIndex = i;
                p.PlayerId = "seat" + i;
                p.TokenId = Account.Vehicle(seat.Vehicle);
                p.IsAI = seat.IsAI;
                p.AvatarId = Array.IndexOf(MenuScreen.Avatars, seat.Avatar) >= 0 ? seat.Avatar : MenuScreen.Avatars[0];
                p.Outfit = Wardrobe.Clean(seat.Outfit);
                p.DisplayName = i == Link.MySeat ? Localization.Get("you")
                    : seat.IsAI ? Localization.Get("computer") + (computers > 1 ? " " + ++computer : "")
                    : seat.Name != "" ? seat.Name : Localization.Get("player") + " " + (i + 1);
                seats.Add(p);
            }
            me = seats[Link.MySeat];
            game.StartMatch(seats, plan.Minutes, plan.BoardSize, plan.Seed);
            PowerCards.Deal(seats, plan.Seats.Select(x => x.Cards).ToList(), plan.Seed + 3);
            if (training != null)
            {
                game.ClocksStopped = true;
                training.Deal(me, seats[1]);
            }
            foreach (var p in seats) shownCash[p] = p.Cash;
        }

        // ---- layout --------------------------------------------------------------

        private void BuildScreen()
        {
            // Pictures cover the whole display; everything to read or press keeps clear of the camera hole.
            Ui.Paint(Ui.Bleed(transform, "background"), "ui_glow", UITheme.Primary900).sprite = null;
            var roomNode = Ui.Bleed(transform, "room");
            roomGroup = roomNode.gameObject.AddComponent<CanvasGroup>();
            room = roomNode.gameObject.AddComponent<SceneView>();
            room.Build(seats, board, Link.Plan.Theme, roomNode.rect.width, roomNode.rect.height, () => dialogs.ShowScores(seats, game.CurrentPlayer));

            var boardNode = Ui.Fill(transform, "board");
            boardGroup = boardNode.gameObject.AddComponent<CanvasGroup>();
            boardView = boardNode.gameObject.AddComponent<BoardView>();
            boardView.Build(board, seats, Link.Plan.Theme);
            room.Felt = (p, mood, seconds) => faces[p].Feel(mood, seconds);
            boardView.OnTile = sq => { if (sq.Property != null && !dialogs.IsOpen) OpenCity(sq.Property); };
            room.RefreshTable(boardView.ShownAt);
            Show(false);

            feed = Ui.Fill(transform, "news");
            DrawNews();
            BuildHud();
            panel = Ui.Fill(transform, "panel");
            powers = Ui.Fill(transform, "powers");
            bubbles = Ui.Fill(transform, "bubbles");
            phrases = Ui.Fill(transform, "phrases");
            sheet = Ui.Fill(transform, "sheet");
            dialogs = Ui.Fill(transform, "dialogs").gameObject.AddComponent<Dialogs>();
            BuildClock();
            if (training != null)
            {
                coach = Ui.Fill(transform, "coach-layer").gameObject.AddComponent<Coach>();
                coach.Where = new Transform[] { panel, dialogs.transform };
                coach.Dialogs = dialogs.transform;
                coach.Skip = PractiseFreely;
            }
            notice = Ui.Node(transform, "notice", 0, -168, 980, 84, .5f, 1);
        }

        private static TextAnchor Lead => Ui.Dir > 0 ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;

        private void BuildHud()
        {
            Ui.IconBtn(transform, "icon_settings", Edge + 48, -Edge - 48, 96, () => dialogs.AskLeave(() => { Link.Leave(); App.Instance.ShowMenu(); }), 0, 1);
            Ui.IconBtn(transform, "icon_sound", Edge + 156, -Edge - 48, 96, () => { Sfx.Muted = !Sfx.Muted; mutedMark.SetActive(Sfx.Muted); }, 0, 1);
            var mark = Ui.Img(transform, "ui_pill", Edge + 156, -Edge - 48, 88, 12, UITheme.Danger, 0, 1);
            mark.transform.localRotation = Quaternion.Euler(0, 0, 45);
            mutedMark = mark.gameObject;
            mutedMark.SetActive(Sfx.Muted);
            Ui.IconBtn(transform, "icon_music", Edge + 264, -Edge - 48, 96, () => { Sfx.NoMusic = !Sfx.NoMusic; noMusicMark.SetActive(Sfx.NoMusic); }, 0, 1);
            var noMusic = Ui.Img(transform, "ui_pill", Edge + 264, -Edge - 48, 88, 12, UITheme.Danger, 0, 1);
            noMusic.transform.localRotation = Quaternion.Euler(0, 0, 45);
            noMusicMark = noMusic.gameObject;
            noMusicMark.SetActive(Sfx.NoMusic);
            Ui.Img(transform, "ui_pill", Edge + 104, -Edge - 142, 208, 68, UITheme.Primary700, 0, 1);
            timer = Ui.Txt(transform, "", Edge + 104, -Edge - 140, 190, 68, 36, Color.white, TextAnchor.MiddleCenter, true, 0, 1);

            chatButton = Ui.IconBtn(transform, "icon_chat", Edge + 264, -Edge - 156, 96, OpenPhrases, 0, 1).gameObject.AddComponent<CanvasGroup>();

            // The players stand under each other in the corner across from the banker.
            // Face on the leading side, name over balance beside it, cities at the end.
            int d = Ui.Dir;
            for (int i = 0; i < seats.Count; i++)
            {
                var p = seats[i];
                var card = Ui.Node(transform, "player", -Edge - CardWidth / 2, -Edge - CardHeight / 2 - i * (CardHeight + 10), CardWidth, CardHeight, 1, 1);
                frames[p] = Ui.Img(card, "ui_card", 0, 0, CardWidth, CardHeight, UITheme.Line);
                Ui.Clickable(Ui.Img(card, "ui_card", 0, 0, CardWidth - 10, CardHeight - 10, UITheme.Surface), () => dialogs.ShowScores(seats, game.CurrentPlayer), false);
                Ui.Img(card, "ui_circle", 119 * d, 0, 92, 92, UITheme.Players[p.SeatIndex]);
                faces[p] = LiveFace.Make(card, p.AvatarId, 119 * d, 0, 82, p.Outfit).GetComponent<LiveFace>();
                grilles[p] = Ui.Img(card, "jail_bars", 119 * d, 0, 86, 94).gameObject;
                Ui.Txt(card, p.DisplayName, -45 * d, 26, 210, 40, 25, UITheme.InkMuted, Lead, true);
                Ui.Img(card, "icon_coin", 42 * d, -19, 38, 38);
                cashTexts[p] = Ui.Txt(card, "", -48 * d, -18, 134, 52, 38, UITheme.Primary600, Lead, true);
                cityTexts[p] = Ui.Txt(card, "", -138 * d, -19, 56, 44, 27, UITheme.InkMuted, TextAnchor.MiddleCenter, true);
                cityIcons[p] = Ui.Img(card, "icon_house", -138 * d, 24, 40, 40).gameObject;
                effects[p] = Ui.Node(card, "effects", -CardWidth / 2 - 34, 0, 0, 0);
            }
            RefreshHud();
        }

        private void RefreshHud()
        {
            foreach (var p in seats)
            {
                Ui.Set(cashTexts[p], p.IsBankrupt ? "-" : Localization.Number(shownCash[p]));
                Ui.Set(cityTexts[p], p.IsBankrupt ? "-" : p.Properties.Count.ToString());
                cityIcons[p].GetComponent<Image>().sprite = Ui.Art(jailed.Contains(p) ? "icon_jail" : "icon_house");
                bool inside = jailed.Contains(p);
                grilles[p].SetActive(inside);
                faces[p].Rest = inside || p.IsBankrupt ? Mood.Sad : Mood.None;
                room.Jail(p, inside);
                // helper cards that were played and still wait for their moment
                Ui.Clear(effects[p]);
                float ex = 0;
                foreach (char c in (p.Shielded ? "s" : "") + (p.BuysAtHalf ? "d" : "") + (p.EarnsDouble ? "x" : ""))
                {
                    Ui.Img(effects[p], "power_" + c, ex, 0, 62, 68);
                    ex -= 66;
                }
                frames[p].color = p == game.CurrentPlayer && game.MatchRunning ? UITheme.Gold500 : UITheme.Line;
            }
            room.Refresh(p => shownCash[p]);
        }

        /// <summary>Show the true balances and buildings, after anything that emits no event.</summary>
        private void Sync()
        {
            foreach (var p in seats) shownCash[p] = p.Cash;
            ShowJail();
            RefreshHud();
            boardView.RefreshBuildings();
            room.RefreshTable(boardView.ShownAt);
        }

        private void ShowJail()
        {
            jailed.Clear();
            foreach (var p in seats) if (p.InJail && !p.IsBankrupt) jailed.Add(p);
        }

        private void Update()
        {
            if (timer == null) return;
            Slide();
            Listen();
            int s = Mathf.CeilToInt(game.MatchTimeRemaining);
            string text = game.TimeExpired ? Localization.Get("last_round") : s / 60 + ":" + (s % 60).ToString("00");
            if (training != null) text = Localization.Get("training");
            ShowClock();
            if (training != null) Teach();
            if (text != timerShown) Ui.Set(timer, timerShown = text);
            if (Link.Online) WatchTheRoom();
        }
        private string timerShown, problemShown;

        // ---- the turn clock ----------------------------------------------------------

        private const int Hurry = 10; // seconds from which the clock turns red
        private RectTransform clock;
        private Image clockRing, clockFill;
        private Text clockText;
        private Player choosing; // the person everybody waits for
        private int clockShown = -1;

        /// <summary>A small square at the top middle with the seconds left, framed in the colour of whoever is choosing. It stays above the cards that open.</summary>
        private void BuildClock()
        {
            clock = Ui.Node(transform, "turn-clock", 0, -62, 108, 108, .5f, 1);
            clockRing = Ui.Img(clock, "ui_card", 0, 0, 108, 108);
            clockFill = Ui.Img(clock, "ui_card", 0, 0, 94, 94, UITheme.Primary900);
            clockText = Ui.Txt(clock, "", 0, 2, 92, 80, 54, Color.white, TextAnchor.MiddleCenter, true);
            clock.gameObject.SetActive(false);
        }

        private void ShowClock()
        {
            bool on = choosing != null && training == null && game.MatchRunning && !Ui.Fast;
            if (clock.gameObject.activeSelf != on) clock.gameObject.SetActive(on);
            if (!on) { clockShown = -1; return; }
            float left = Mathf.Max(0, game.TurnTimeRemaining);
            int s = Mathf.CeilToInt(left);
            bool hurry = s <= Hurry;
            float beat = hurry && choosing == me ? 1 + .05f * Mathf.Sin(left * Mathf.PI * 2) : 1;
            clock.localScale = new Vector3(beat, beat, 1);
            if (s == clockShown) return;
            if (choosing == me && s <= 5 && s > 0 && clockShown > s) Sfx.Play("tick", .9f, 1.5f);
            clockShown = s;
            Ui.Set(clockText, s.ToString());
            clockFill.color = hurry ? UITheme.Danger : UITheme.Primary900;
            clockRing.color = hurry ? Color.white : UITheme.Players[choosing.SeatIndex];
        }

        // ---- training ------------------------------------------------------------------

        private void Teach()
        {
            var lesson = training.Now;
            if (lesson == null || !lesson.Mine || !choiceOpen) { coach.Hide(); return; }
            coach.Show(lesson, training.Number, training.Count, dialogs.IsOpen ? Coach.Place.Dialog : onBoard ? Coach.Place.Board : Coach.Place.Room);
        }

        /// <summary>No more lessons: cities, money and cards to try everything with.</summary>
        private void PractiseFreely()
        {
            training.Free(me, seats[1], board);
            coach.Hide();
            Sync();
            if (!choiceOpen) return;
            if (!canManage) choice = MatchAction.Pass; // the city on offer may be a present now
            else { dialogs.Close(); Panel(panelStatus, panelButtons); }
        }

        private IEnumerator Graduate()
        {
            yield return GoTo(false);
            Sfx.Play("win");
            bool free = false;
            dialogs.ShowTrained(() => free = true, () => App.Instance.ShowMatch(), () => App.Instance.ShowMenu());
            while (!free) yield return null;
            dialogs.Close();
            PractiseFreely();
        }

        private void WatchTheRoom()
        {
            string problem = Link.Problem;
            if (problem != problemShown)
            {
                problemShown = problem;
                Ui.Clear(notice);
                if (problem != null)
                {
                    Ui.Img(notice, "ui_pill", 0, 0, 940, 84, UITheme.Danger);
                    Ui.Txt(notice, Localization.Get(problem), 0, 2, 860, 84, UITheme.Body, Color.white, TextAnchor.MiddleCenter, true);
                }
            }
            foreach (var p in seats)
                if (!p.IsBankrupt && game.MatchRunning && Link.IsAway(p.SeatIndex) != away.Contains(p))
                    News(away.Add(p) ? "computer_plays" : away.Remove(p) ? "came_back" : "", p, null, 0, false, false);
        }

        /// <summary>
        /// One line of news. It is written to the person holding the phone: "you
        /// bought", not "you buys". The amount goes in its own coloured tag.
        /// </summary>
        private void News(string key, Player who, string detail = null, int amount = 0, bool plain = false, bool sayYou = true, string brief = null)
        {
            string Say(string about) => Localization.Format(sayYou && who == me ? key + "_you" : key, who == null ? "" : who.DisplayName, about);
            news.Insert(0, new NewsItem
            {
                Who = who,
                Text = Say(detail),
                Brief = Say(brief ?? detail),
                Amount = amount == 0 ? null : plain ? amount.ToString() : (amount > 0 ? "+" : "-") + Localization.Number(Math.Abs(amount)),
                Colour = plain ? UITheme.Primary600 : amount > 0 ? UITheme.Success : UITheme.Danger
            });
            if (news.Count > NewsKept) news.RemoveAt(NewsKept);
            if (!Ui.Fast) DrawNews();
        }

        private void DrawNews()
        {
            Ui.Clear(feed);
            float width = ((RectTransform)transform).rect.width;
            NewsItem last = news.Count == 0 ? null : news[0];
            if (onBoard)
            {
                // Beside the board: a small card above the two round buttons.
                float w = Mathf.Min(400, width / 2 - BoardView.Size / 2 - 40);
                NewsBar(last, Edge + w / 2, Edge + BarHeight + 74, w, 116, 0);
            }
            else
            {
                float from = Edge + 3 * BarHeight + 38, to = width - Edge - MainWidth - 14, w = Mathf.Min(1040, to - from);
                NewsBar(last, (from + to) / 2, Edge + BarHeight / 2, w, 84, 0);
            }
            if (open) FillSheet();
        }

        /// <summary>The last thing that happened. Pressing it brings up everything before it.</summary>
        private void NewsBar(NewsItem item, float x, float y, float w, float h, float anchor)
        {
            bool line = w > 600;
            int d = Ui.Dir;
            string shape = line ? "ui_pill" : "ui_card";
            var bar = Ui.Node(feed, "news-bar", x, y, w, h, anchor, 0);
            Ui.Img(bar, shape, 0, 0, w + 6, h + 6, UITheme.Primary200);
            Ui.Clickable(Ui.Img(bar, shape, 0, 0, w, h, UITheme.Surface), OpenSheet, false);
            float head = w / 2 - (line ? 48 : 42);
            // an arrow pointing up
            foreach (int side in new[] { -1, 1 })
                Ui.Img(bar, "ui_pill", -head * d + side * 8, line ? 0 : 22, 28, 8, UITheme.Primary200).transform.localRotation = Quaternion.Euler(0, 0, -45 * side);
            if (item == null)
            {
                Ui.Txt(bar, Localization.Get("latest"), 0, 1, w - 160, h, 30, UITheme.InkMuted, TextAnchor.MiddleCenter, true);
                return;
            }
            if (item.Who != null) Face(bar, item.Who, head * d, line ? 0 : 16, line ? 68 : 58);
            float tag = item.Amount == null ? 0 : 150, room = line ? w - 96 - 84 - tag : w - 170;
            Ui.Txt(bar, line ? item.Text : item.Brief, (head - 46 - room / 2) * d, line ? 1 : item.Amount == null ? 0 : 18, room, h, line ? 32 : 24, UITheme.Ink, Lead, true);
            if (item.Amount != null) Amount(bar, item, line ? (-head + 46 + tag / 2) * d : (head - 46 - 60) * d, line ? 0 : -34, line ? tag : 120, line ? 54 : 38);
        }

        private static void Face(Transform parent, Player p, float x, float y, float size)
        {
            Ui.Img(parent, "ui_circle", x, y, size, size, UITheme.Players[p.SeatIndex]);
            LiveFace.Make(parent, p.AvatarId, x, y, size - 6, p.Outfit);
        }

        private static void Amount(Transform parent, NewsItem item, float x, float y, float w, float h)
        {
            Ui.Img(parent, "ui_pill", x, y, w, h, item.Colour);
            Ui.Txt(parent, item.Amount, x, y + 1, w - 10, h, h * .56f, Color.white, TextAnchor.MiddleCenter, true);
        }

        // ---- chat -------------------------------------------------------------------------

        private const float ChatEvery = 2.5f; // seconds between two lines of one player
        private const int LogLines = 4;
        private float chatWait, bubbleLeft, answerIn, sinceTyped;
        private string answer;
        private Player answering;
        private RectTransform bubble, log;
        private TouchScreenKeyboard keyboard;
        private readonly HashSet<Player> mutedPlayers = new HashSet<Player>(); // on this phone, for this match
        private readonly List<KeyValuePair<Player, string>> lines = new List<KeyValuePair<Player, string>>();

        private void OpenPhrases()
        {
            if (chatWait > 0) return;
            Ui.Clear(phrases);
            var back = Ui.Paint(Ui.Bleed(phrases, "shade"), "ui_glow", new Color(.05f, .09f, .2f, .45f));
            back.sprite = null;
            Ui.Clickable(back, ClosePhrases, false);
            var box = Ui.Node(phrases, "phrase-box", 0, 0, 1240, 1000);
            Ui.Card(box, 0, 0, 1240, 1000);
            int d = Ui.Dir;
            var people = seats.Where(p => p != me && !p.IsAI).ToList();
            Ui.Txt(box, Localization.Get("chat"), 0, people.Count > 0 ? 448 : 436, 460, 70, UITheme.H2, UITheme.Primary700, TextAnchor.MiddleCenter, true);
            Ui.Btn(box, Localization.Get("close"), -480 * d, 436, 220, 80, UITheme.SurfaceAlt, ClosePhrases, null, .5f, .5f, UITheme.Primary700);
            if (people.Count > 0) Ui.Txt(box, Localization.Get("chat_mute"), 0, 396, 460, 40, UITheme.Caption, UITheme.InkMuted);
            for (int i = 0; i < people.Count; i++)
            {
                var p = people[i];
                float x = (550 - i * 100) * d;
                Ui.Clickable(Ui.Img(box, "ui_circle", x, 436, 92, 92, UITheme.Players[p.SeatIndex]), () =>
                {
                    if (!mutedPlayers.Remove(p)) mutedPlayers.Add(p);
                    OpenPhrases();
                }, false).gameObject.name = "mute";
                LiveFace.Make(box, p.AvatarId, x, 436, 82, p.Outfit);
                if (mutedPlayers.Contains(p)) Ui.Img(box, "ui_pill", x, 436, 92, 12, UITheme.Danger).transform.localRotation = Quaternion.Euler(0, 0, 45);
            }
            log = Ui.Node(box, "log", 0, 262, 1150, 214);
            DrawLog();
            for (int i = 0; i < QuickChat.Count; i++)
            {
                int phrase = i;
                var b = Ui.Btn(box, Localization.Get("chat_" + i), (388 - i % 3 * 388) * d, 88 - i / 3 * 106, 372, 94, UITheme.Primary600, () => Send(QuickChat.Phrase(phrase)));
                b.gameObject.name = "phrase";
            }
            Ui.Img(box, "ui_pill", 0, -412, 1150, 112, UITheme.Primary600);
            Ui.Clickable(Ui.Img(box, "ui_pill", 0, -412, 1140, 102, UITheme.Bg), Write, false).gameObject.name = "write";
            Ui.Img(box, "icon_chat", 510 * d, -412, 62, 62);
            Ui.Txt(box, Localization.Get("chat_type"), 0, -410, 900, 100, UITheme.H3, UITheme.InkMuted);
        }

        /// <summary>The last lines that were said, the newest at the bottom.</summary>
        private void DrawLog()
        {
            if (log == null) return;
            Ui.Clear(log);
            Ui.Img(log, "ui_tile", 0, 0, 1150, 214, UITheme.SurfaceAlt);
            if (lines.Count == 0) Ui.Txt(log, Localization.Get("chat_empty"), 0, 0, 1000, 60, UITheme.Body, UITheme.InkMuted);
            var side = Ui.Dir > 0 ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
            for (int i = 0; i < lines.Count; i++)
            {
                float y = 75 - i * 50;
                Ui.Img(log, "ui_circle", 545 * Ui.Dir, y, 20, 20, UITheme.Players[lines[i].Key.SeatIndex]);
                Ui.Txt(log, lines[i].Key.DisplayName, 415 * Ui.Dir, y, 220, 48, 30, UITheme.InkMuted, side, true);
                Ui.Txt(log, QuickChat.Words(lines[i].Value), -130 * Ui.Dir, y, 850, 48, 32, UITheme.Primary900, side, true);
            }
        }

        private void ClosePhrases() { Ui.Clear(phrases); log = null; }

        /// <summary>The phone's keyboard has its own text box; its done key sends.</summary>
        private void Write()
        {
            sinceTyped = 0;
            keyboard = TouchScreenKeyboard.Open("", TouchScreenKeyboardType.Default, true, false, false, false, "", QuickChat.MaxLength);
        }

        private void ReadKeyboard()
        {
            if (keyboard.status == TouchScreenKeyboard.Status.Visible) { sinceTyped = 0; return; }
            // The last letter can arrive just after the keyboard closes.
            if ((sinceTyped += Time.deltaTime) < .4f) return;
            string text = keyboard.status == TouchScreenKeyboard.Status.Done ? QuickChat.Clean(keyboard.text) : "";
            keyboard = null;
            if (text != "") Send(QuickChat.Typed(text));
        }

        private void Send(string line)
        {
            ClosePhrases();
            if (chatWait > 0) return;
            chatWait = ChatEvery;
            Link.Say(line);
            ShowLine(me, line);
            if (Link.Online) return;
            // somebody at the table answers
            var others = seats.Where(p => p.IsAI && !p.IsBankrupt).ToList();
            if (others.Count == 0) return;
            answering = others[UnityEngine.Random.Range(0, others.Count)];
            answer = QuickChat.Answer(line, UnityEngine.Random.Range(0, 100));
            answerIn = 1.9f;
        }

        /// <summary>A line shows over the player at the table, or beside their card while the board is up.</summary>
        private void ShowLine(Player p, string said)
        {
            if (mutedPlayers.Contains(p)) return;
            lines.Add(new KeyValuePair<Player, string>(p, said));
            if (lines.Count > LogLines) lines.RemoveAt(0);
            DrawLog();
            if (Ui.Fast) return;
            string line = QuickChat.Words(said);
            float seconds = 2.8f + line.Length * .06f; // time to read it
            Sfx.Play("card", .6f, 1.3f);
            if (QuickChat.MoodOf(said) != Mood.None) room.Feel(p, QuickChat.MoodOf(said), seconds);
            if (!onBoard) { room.Chat(p, line, seconds); return; }
            Ui.Clear(bubbles);
            bool tall = line.Length > 24;
            float w = Mathf.Clamp(110 + line.Length * 17, 220, 480), h = tall ? 104 : 84;
            bubble = Ui.Node(bubbles, "bubble", -Edge - CardWidth - 22 - w / 2, -Edge - CardHeight / 2 - p.SeatIndex * (CardHeight + 10), w, h, 1, 1);
            var tip = Ui.Img(bubble, "ui_tile", w / 2 - 4, 0, 28, 28, UITheme.Players[p.SeatIndex]);
            tip.transform.localRotation = Quaternion.Euler(0, 0, 45);
            Ui.Img(bubble, "ui_pill", 0, 0, w, h, UITheme.Players[p.SeatIndex]);
            Ui.Img(bubble, "ui_pill", 0, 0, w - 10, h - 10, UITheme.Surface);
            Ui.Txt(bubble, line, 0, 1, w - (tall ? 70 : 40), h - 10, tall ? 29 : 34, UITheme.Primary900, TextAnchor.MiddleCenter, true);
            bubbleLeft = seconds;
        }

        private void Listen()
        {
            int seat; string line;
            if (keyboard != null) ReadKeyboard();
            while (Link.TryHear(out seat, out line)) if (seat < seats.Count) ShowLine(seats[seat], line);
            chatWait -= Time.deltaTime;
            chatButton.alpha = chatWait > 0 ? .5f : 1;
            if (answering != null && (answerIn -= Time.deltaTime) <= 0)
            {
                if (!answering.IsBankrupt) ShowLine(answering, answer);
                answering = null;
            }
            if (bubble == null || (bubbleLeft -= Time.deltaTime) > 0) return;
            Ui.Clear(bubbles);
            bubble = null;
        }

        // ---- the sheet with everything that happened ------------------------------------

        private const float SheetWidth = 1500, RowHeight = 88;
        private bool open;
        private float slid; // 0 below the display, 1 up
        private RectTransform card, list;
        private Image shade;

        private void OpenSheet()
        {
            open = true;
            Ui.Clear(sheet);
            var back = Ui.Bleed(sheet, "shade");
            shade = Ui.Paint(back, "ui_glow", new Color(.05f, .09f, .2f, 0));
            shade.sprite = null;
            Ui.Clickable(shade, CloseSheet, false);
            float h = SheetHeight;
            card = Ui.Node(sheet, "sheet-card", 0, -h, SheetWidth, h, .5f, 0);
            Ui.Card(card, 0, 0, SheetWidth, h);
            Ui.Txt(card, Localization.Get("latest"), 0, h / 2 - 60, 800, 70, UITheme.H2, UITheme.Primary700, TextAnchor.MiddleCenter, true);
            Ui.Btn(card, Localization.Get("close"), -(SheetWidth / 2 - 160) * Ui.Dir, h / 2 - 60, 240, 84, UITheme.Primary600, CloseSheet);
            // The list can be dragged; a press anywhere on it closes the sheet.
            var window = Ui.Node(card, "window", 0, -52, SheetWidth - 60, h - 150);
            window.gameObject.AddComponent<RectMask2D>();
            var touch = Ui.Img(window, "ui_tile", 0, 0, SheetWidth - 60, h - 150, UITheme.Surface);
            Ui.Clickable(touch, CloseSheet, false);
            list = Ui.Node(window, "list", 0, 0, SheetWidth - 60, 0, .5f, 1);
            list.pivot = new Vector2(.5f, 1);
            var scroll = window.gameObject.AddComponent<ScrollRect>();
            scroll.content = list;
            scroll.viewport = window;
            scroll.horizontal = false;
            scroll.scrollSensitivity = 40;
            FillSheet();
        }

        private float SheetHeight => ((RectTransform)transform).rect.height - 70;

        private void CloseSheet() => open = false;

        private void FillSheet()
        {
            Ui.Clear(list);
            int d = Ui.Dir;
            float half = (SheetWidth - 60) / 2;
            list.sizeDelta = new Vector2(SheetWidth - 60, Mathf.Max(1, news.Count) * RowHeight);
            if (news.Count == 0) Ui.Txt(list, Localization.Get("no_news"), 0, -200, 1200, 100, UITheme.H3, UITheme.InkMuted, TextAnchor.MiddleCenter, false, .5f, 1);
            for (int i = 0; i < news.Count; i++)
            {
                var item = news[i];
                var row = Ui.Node(list, "row", 0, -RowHeight * (i + .5f), SheetWidth - 60, RowHeight, .5f, 1);
                if (i % 2 == 0) Ui.Img(row, "ui_tile", 0, 0, SheetWidth - 70, RowHeight - 4, i == 0 ? UITheme.Primary50 : UITheme.Bg);
                if (item.Who != null) Face(row, item.Who, (half - 60) * d, 0, 70);
                Ui.Txt(row, item.Text, (half - 120 - 500) * d, 1, 1000, 60, 33, i == 0 ? UITheme.Ink : UITheme.InkMuted, Lead, true);
                if (item.Amount != null) Amount(row, item, -(half - 110) * d, 0, 170, 56);
            }
        }

        private void Slide()
        {
            if (card == null) return;
            slid = Mathf.MoveTowards(slid, open ? 1 : 0, Time.deltaTime / .28f);
            float h = SheetHeight, k = Ui.InOut(slid);
            card.anchoredPosition = new Vector2(0, -h / 2 - 60 + (h + 40) * k);
            shade.color = new Color(.05f, .09f, .2f, .55f * k);
            if (open || slid > 0) return;
            Ui.Clear(sheet);
            card = null;
        }

        // ---- table and board views ---------------------------------------------------

        private const float Behind = .22f; // the room stays faintly visible around the board

        private void Show(bool boardOnTop)
        {
            onBoard = boardOnTop;
            boardGroup.alpha = boardOnTop ? 1 : 0;
            roomGroup.alpha = boardOnTop ? Behind : 1;
            boardGroup.blocksRaycasts = boardOnTop;
            roomGroup.blocksRaycasts = !boardOnTop;
        }

        private IEnumerator GoTo(bool toBoard)
        {
            if (onBoard == toBoard) yield break;
            boardGroup.blocksRaycasts = toBoard;
            roomGroup.blocksRaycasts = !toBoard;
            onBoard = toBoard;
            if (!toBoard) room.RefreshTable(boardView.ShownAt);
            if (toBoard) DrawNews(); // the long bar would cover the board, so it comes back after it
            var inner = (RectTransform)boardGroup.transform;
            // The board grows out of the table and shrinks back into it.
            yield return Ui.Tween(.42f, Ui.InOut, k =>
            {
                float v = toBoard ? k : 1 - k, s = .45f + .55f * v;
                boardGroup.alpha = Mathf.Clamp01(v * 1.6f);
                roomGroup.alpha = 1 - (1 - Behind) * v;
                inner.localScale = new Vector3(s, s, 1);
            });
            if (!toBoard) DrawNews();
        }

        // ---- decisions ----------------------------------------------------------------

        private bool choiceOpen, reopen;
        private Property lastManaged;
        private MatchAction act; // the decision that Decide just delivered

        private void Pick(string value)
        {
            if (!choiceOpen) return;
            if (training != null && !training.Accepts(value)) coach.Nudge();
            else choice = value;
        }

        /// <summary>
        /// The turn clock for a decision. One full clock covers a throw and everything
        /// decided around it, and only runs while the player is choosing.
        /// </summary>
        private enum Clock { Full, GoOn, Landing, Bid }

        /// <summary>
        /// Wait for the next decision of the match. On the host it is made here:
        /// by the person holding the phone, by the computer, or by a request from
        /// another phone. Everywhere else it arrives through the link.
        /// </summary>
        private IEnumerator Decide(Player p, Func<string, bool> allowed, Func<string> computer, string onTimeout, float think = 0, Clock time = Clock.GoOn)
        {
            const float Patience = 12; // for a phone that is still showing the last move
            bool mine = p == me, asked = false, decidedHere = false;
            float waited = 0;
            if (training != null && training.GiveHouses(me, board, bank, game.HousesForHotel)) yield return Raise(board.PropertiesInGroup(Training.Groups[0]));
            choice = null;
            choiceOpen = mine;
            if (time == Clock.Full) game.RestartTurnClock();
            if (time == Clock.Landing) game.SetTurnClock(Mathf.Max(game.TurnTimeRemaining, GameConfig.LandingSeconds));
            if (time == Clock.Bid) game.SetTurnClock(GameConfig.AuctionTimerSeconds);
            game.TurnClockRunning = true;
            while (true)
            {
                if (Link.MustReplay) yield return StartOver();
                if (Link.TryNext(out act)) break;
                CatchUp(false);
                string c = null;
                bool late = game.TurnTimeRemaining <= 0;
                choosing = p.IsAI || Link.IsAway(p.SeatIndex) ? null : p;
                if (Link.IsHost)
                {
                    if (p.IsAI && training != null && training.Now != null) { if (waited >= think) c = training.Now.Choice; }
                    else if (p.IsAI || Link.IsAway(p.SeatIndex)) { if (waited >= think) c = computer(); }
                    else if (mine) c = choice ?? (late ? onTimeout : null);
                    else if (!Link.TryRequest(p.SeatIndex, Link.Position, out c) || !allowed(c)) c = game.TurnTimeRemaining < -Patience && waited > Patience ? onTimeout : null;
                    if (c != null)
                    {
                        if (mine && choice == null) News("time_up", me, sayYou: false);
                        int fixedDice = training == null ? 0 : training.DiceSeed();
                        if (training != null) training.Next();
                        Link.Commit(new MatchAction
                        {
                            Choice = c,
                            Seed = c != MatchAction.Roll ? 0 : fixedDice != 0 ? fixedDice : MatchAction.NewSeed(),
                            SecondsLeft = Mathf.CeilToInt(game.MatchTimeRemaining),
                            LastRound = game.MatchTimeRemaining <= 0 || Link.NearlyFull,
                            Check = game.Fingerprint()
                        });
                        decidedHere = true;
                        continue;
                    }
                }
                else if (mine && !asked && (choice != null || late))
                {
                    if (choice == null) News("time_up", me, sayYou: false);
                    Link.Request(Link.Position, choice ?? onTimeout);
                    asked = true;
                    choiceOpen = false;
                    dialogs.Close();
                    Panel(Localization.Get("sent"));
                }
                waited += Time.deltaTime;
                yield return null;
            }
            choiceOpen = canManage = game.TurnClockRunning = false;
            choosing = null;
            ShowClock(); // gone now, not a frame later: the dice may already be falling
            if (mine) dialogs.Close();
            if (Link.Behind > 6) CatchUp(true);
            if (act.Check != game.Fingerprint()) yield return StartOver();
            game.SyncClock(decidedHere ? game.MatchTimeRemaining : act.SecondsLeft, act.LastRound);
            if (act.Seed != 0) dice.SetSeed(act.Seed);
        }

        /// <summary>Play what was missed without motion, then draw where the match is now.</summary>
        private void CatchUp(bool on)
        {
            if (Ui.Fast == on || !Link.Online) return;
            Ui.Fast = on;
            if (on) return;
            Sync();
            DrawNews();
        }

        /// <summary>This phone and the room do not agree: play the room's list from its start.</summary>
        private IEnumerator StartOver()
        {
            App.Instance.Replay(this);
            while (true) yield return null; // this screen is gone at the end of the frame
        }

        // ---- the player's own property ---------------------------------------------------

        private bool CanManage(Player p, string c)
        {
            char what;
            int square;
            if (!MatchAction.IsProperty(c, out what, out square) || square >= board.Size) return false;
            var city = board.GetSquare(square).Property;
            if (city != null && MatchAction.IsAuction(what)) return game.CanAuction(p, city);
            return city != null && city.Owner == p && dialogs.Actions(city, p, game, bank).Contains(what);
        }

        /// <summary>Carry out the decision if it was about a property.</summary>
        private bool Manage(Player p)
        {
            char what;
            int square;
            if (!MatchAction.IsProperty(act.Choice, out what, out square)) return false;
            var city = board.GetSquare(square).Property;
            bool done = false;
            int before = p.Cash;
            switch (what)
            {
                case 'h': done = bank.BuildHouse(p, city); break;
                case 't': done = bank.BuildHotel(p, city, game.HousesForHotel); break;
                case 'x': done = bank.SellHouse(p, city); break;
                case 'm': done = bank.Mortgage(p, city); break;
                case 'u': done = bank.Unmortgage(p, city); break;
            }
            if (!done) return true;
            if (what == 'h' || what == 't') raised = city; else Sfx.Play("coin");
            if (what == 'x') lowered = city;
            News(what == 'h' || what == 't' ? "built_in" : what == 'x' ? "sold_in" : what == 'm' ? "mortgaged_it" : "freed_it", p, NameOf(city), p.Cash - before);
            lastManaged = city;
            reopen = p == me && (training == null || training.Now == null);
            if (raised == null && lowered == null) Sync();
            return true;
        }

        private Property raised, lowered; // built on or sold by the last decision, and not shown yet

        /// <summary>What was built or sold is shown on the board, close enough to see it.</summary>
        private IEnumerator ShowBuilding()
        {
            var built = raised;
            var sold = lowered;
            raised = lowered = null;
            if (built != null) yield return Raise(new List<Property> { built });
            if (sold == null) yield break;
            if (Ui.Fast) { Sync(); yield break; }
            yield return GoTo(true);
            yield return boardView.Zoom(boardView.Centre(SquareOf(sold)), 2.4f);
            yield return Ui.Wait(.25f);
            Sync();
            yield return Ui.Wait(.6f);
            yield return boardView.Zoom(Vector2.zero, 1);
        }

        private int SquareOf(Property city) => board.Squares.First(q => q.Property == city).Index;

        /// <summary>New buildings come down on their cities: one close up, several at once from further away.</summary>
        private IEnumerator Raise(List<Property> cities)
        {
            if (cities == null || cities.Count == 0 || Ui.Fast) { Sync(); yield break; }
            var at = cities.Select(SquareOf).ToList();
            yield return GoTo(true);
            Vector2 middle = Vector2.zero;
            foreach (int i in at) middle += boardView.Centre(i) * (1f / at.Count);
            bool near = at.All(i => (boardView.Centre(i) - middle).x * (boardView.Centre(i) - middle).x + (boardView.Centre(i) - middle).y * (boardView.Centre(i) - middle).y < 160 * 160);
            if (near) yield return boardView.Zoom(middle, 2.4f);
            yield return boardView.Raise(at);
            Sync();
            yield return Ui.Wait(near ? .8f : 1.1f);
            if (near) yield return boardView.Zoom(Vector2.zero, 1);
        }

        private static string NameOf(Property p) => Localization.Pick(p.NameAr, p.NameEn);

        // ---- helper cards ------------------------------------------------------------------

        private bool CanPlay(string c)
        {
            char card;
            int steps;
            return MatchAction.IsCard(c, out card, out steps) && game.CanPlayCard(card, steps);
        }

        /// <summary>The computer's helper card if it wants one now, or its ordinary choice.</summary>
        private string Computer(Player p, string otherwise) => ai.CardToPlay(p) ?? (otherwise == MatchAction.AutoBuild ? ai.CityToAuction(p) : null) ?? otherwise;

        private void OpenHand() => dialogs.ShowHand(me, choiceOpen && canManage, CanPlay, game.CurrentPlayer == me ? SquareAhead : (Func<int, string>)null, Pick);

        private string SquareAhead(int steps)
        {
            var sq = board.GetSquare((me.Position + steps) % board.Size);
            return sq.Property != null ? NameOf(sq.Property) : Localization.Pick(sq.NameAr, sq.NameEn);
        }

        /// <summary>Carry out the decision if it was a helper card.</summary>
        private IEnumerator PlayPower(Player p)
        {
            char card;
            int steps;
            if (!MatchAction.IsCard(act.Choice, out card, out steps) || !game.CanPlayCard(card, steps)) yield break;
            if (p == me) Panel("");
            News("used_card", p, PowerCardView.NameOf(card));
            yield return ShowPower(p, card);
            game.PlayCard(card, steps);
            if (card == PowerCards.JailKey) { News("left_jail", p); Sfx.Play("key"); ShowJail(); room.Feel(p, Mood.Joy, 2.8f); }
            RefreshHud();
        }

        /// <summary>The card comes up large over the table and flies to its player.</summary>
        private IEnumerator ShowPower(Player p, char card)
        {
            if (Ui.Fast) yield break;
            Sfx.Play("power");
            var light = Ui.Img(powers, "ui_glow", 0, 0, 1100, 1100, new Color(1f, .9f, .55f, 0));
            var view = PowerCardView.Make(powers, card, 0, 10, 400);
            Ui.Img(view, "ui_circle", 160 * Ui.Dir, 195, 116, 116, UITheme.Players[p.SeatIndex]);
            LiveFace.Make(view, p.AvatarId, 160 * Ui.Dir, 195, 104, p.Outfit);
            yield return Ui.Tween(.36f, Ui.OutBack, k =>
            {
                view.localScale = new Vector3(Mathf.Max(.02f, k), Mathf.Max(.02f, k), 1);
                light.color = new Color(1f, .9f, .55f, .85f * Mathf.Clamp01(k));
            });
            yield return Ui.Wait(1f);
            Rect all = ((RectTransform)transform).rect;
            Vector2 to = new Vector2(all.width / 2 - Edge - CardWidth, all.height / 2 - Edge - CardHeight / 2 - p.SeatIndex * (CardHeight + 10));
            yield return Ui.Tween(.38f, Ui.InOut, k =>
            {
                view.anchoredPosition = Vector2.LerpUnclamped(new Vector2(0, 10), to, k);
                view.localScale = new Vector3(1 - .85f * k, 1 - .85f * k, 1);
                light.color = new Color(1f, .9f, .55f, .85f * (1 - k));
            });
            Destroy(view.gameObject);
            Destroy(light.gameObject);
        }

        /// <summary>
        /// Ask until the answer moves the turn on: anything but the player's own
        /// property and the helper cards that only wait for their moment.
        /// </summary>
        private bool Waits()
        {
            char card;
            int steps;
            return MatchAction.IsCard(act.Choice, out card, out steps) && card != PowerCards.Steps && card != PowerCards.RollAgain;
        }

        private const string Key = "kk"; // MatchAction.Card + PowerCards.JailKey

        private IEnumerator AskMain(Player p, string status, object[] button, string main, string computer, float think)
        {
            bool first = game.CanRoll, done; // a throw brings a new clock
            do
            {
                if (p == me)
                {
                    canManage = true;
                    // From jail the key is offered beside the end of the turn.
                    string now = p.InJail ? Localization.Get("jail_note") : status;
                    if (CanPlay(Key)) Panel(now, button, Option("card_k", Key, UITheme.Primary700, "icon_key"));
                    else Panel(now, button);
                    if (reopen) OpenCity(lastManaged);
                    reopen = false;
                }
                yield return Decide(p, c => c == main || CanManage(p, c) || CanPlay(c), () => Computer(p, computer), main, think, first ? Clock.Full : Clock.GoOn);
                first = false;
                yield return PlayPower(p);
                Property lot;
                bool offered = Offers(p, out lot);
                if (lot != null) yield return RunAuction(p, lot);
                done = !offered && !Manage(p) && !Waits();
                yield return ShowBuilding();
            }
            while (!done);
            if (p == me) Panel(status);
        }

        private string panelStatus;
        private object[][] panelButtons;

        /// <summary>
        /// The bottom corners: what to do now under the right thumb, the two lists
        /// under the left one. With nothing to do, the corner says who is playing.
        /// </summary>
        private void Panel(string status, params object[][] buttons) // { key, value, colour, icon }
        {
            Ui.Clear(panel);
            panelStatus = status;
            panelButtons = buttons;
            float x = -Edge - MainWidth / 2, y = Edge + BarHeight / 2;
            if (status != "")
            {
                // over the buttons, or in their place
                float above = buttons.Length == 0 ? y : y + buttons.Length * (BarHeight + 14) - 14;
                Ui.Img(panel, "ui_pill", x, above, MainWidth, buttons.Length == 0 ? 84 : 64, buttons.Length == 0 ? UITheme.Primary50 : UITheme.Primary700, 1, 0);
                Ui.Txt(panel, status, x, above + 2, MainWidth - 40, 60, buttons.Length == 0 ? 32 : 28, buttons.Length == 0 ? UITheme.Primary700 : Color.white, TextAnchor.MiddleCenter, true, 1, 0);
            }
            for (int i = 0; i < buttons.Length; i++)
            {
                var b = buttons[i];
                string value = (string)b[1];
                Ui.Btn(panel, Localization.Get((string)b[0]), x, y + i * (BarHeight + 14), MainWidth, BarHeight + 8, (Color)b[2], () => Pick(value), (string)b[3], 1, 0).gameObject.name = "do-" + value;
            }
            Ui.IconBtn(panel, "icon_house", Edge + BarHeight / 2, y, BarHeight, () => dialogs.ShowMyCities(me, OpenCity), 0, 0).gameObject.name = "my-cities";
            Ui.IconBtn(panel, "icon_trophy", Edge + BarHeight * 1.5f + 12, y, BarHeight, () => dialogs.ShowScores(seats, game.CurrentPlayer), 0, 0);
            float hx = Edge + BarHeight * 2.5f + 24;
            Ui.IconBtn(panel, "icon_shield", hx, y, BarHeight, OpenHand, 0, 0).gameObject.name = "my-cards";
            if (me.Cards == "") return;
            Ui.Img(panel, "ui_circle", hx + 38, y + 38, 42, 42, UITheme.Danger, 0, 0);
            Ui.Txt(panel, me.Cards.Length.ToString(), hx + 38, y + 39, 40, 40, 27, Color.white, TextAnchor.MiddleCenter, true, 0, 0);
        }

        private static object[] Option(string key, string value, Color colour, string icon = null) => new object[] { key, value, colour, icon };

        private void OpenCity(Property p) =>
            dialogs.ShowCity(p, me, game, bank, canManage, what =>
            {
                if (MatchAction.IsAuction(what)) dialogs.AskOpening(p, how => Pick(how.ToString() + SquareOf(p)));
                else Pick(what.ToString() + SquareOf(p));
            });

        // ---- the match ----------------------------------------------------------------------

        private IEnumerator Play()
        {
            if (Link.Behind > 6) CatchUp(true);
            else { Panel(Localization.Get("start_match")); room.BankerSays("bank_hello"); }
            yield return Ui.Wait(1.6f);
            while (game.MatchRunning)
            {
                yield return Turn(game.CurrentPlayer);
                if (!game.MatchRunning || me.IsBankrupt && !Link.Online) break;
                if (training != null && training.JustFinished) yield return Graduate();
                game.EndTurn();
                yield return Replay(); // whoever sits in jail misses this turn
            }
            CatchUp(false);
            yield return GoTo(false);
            CatchUp(false);
            var winner = game.Winner ?? game.Players.OrderByDescending(p => p.NetWorth()).First();
            Sync();
            Sfx.Play("win");
            Panel("");
            room.Spotlight(winner);
            room.Happy(winner, "say_win");
            yield return Ui.Wait(1.6f);
            dialogs.ShowWinner(seats, winner, winner == me, Profile.Finish(Link, me, winner == me), Link.Online ? "back_to_room" : "play_again",
                () => App.Instance.AfterMatch(Link), () => { Link.Leave(); App.Instance.ShowMenu(); });
        }

        private IEnumerator Turn(Player p)
        {
            bool human = p == me;
            yield return GoTo(false);
            RefreshHud();
            room.StartTurn(p);
            if (human) Sfx.Play("turn");
            string status = human ? Localization.Get("your_turn") : Localization.Format("turn_of", p.DisplayName);
            if (!human) { Panel(status); yield return Ui.Wait(.5f); }

            string again = null;
            while (true)
            {
                while (game.CanRoll && game.CurrentPlayer == p)
                {
                    yield return AskMain(p, again != null ? Localization.Get(again) : status,
                        Option("roll_dice", MatchAction.Roll, UITheme.Primary600, "icon_dice"), MatchAction.Roll, MatchAction.Roll, .6f);
                    if (!act.Choice.StartsWith(MatchAction.Card + PowerCards.Steps)) game.RollDice();
                    yield return Replay();
                    if (p.IsBankrupt || !game.MatchRunning) yield break;
                    yield return OfferLanding(p);
                    again = "roll_again";
                    if (game.CanRoll && !Ui.Fast) { yield return GoTo(false); room.Happy(p, "say_double"); }
                }

                yield return AskMain(p, status, Option("end_turn", MatchAction.End, UITheme.Success), MatchAction.End, MatchAction.AutoBuild, .3f);
                if (act.Choice != MatchAction.Card + PowerCards.RollAgain) break;
                again = "card_again";
            }
            if (act.Choice == MatchAction.AutoBuild)
            {
                int before = p.Cash;
                var size = p.Properties.ToDictionary(q => q, q => q.HasHotel ? 9 : q.Houses);
                ai.BuildPhase(p);
                if (p.Cash != before)
                {
                    News("built", p, null, p.Cash - before);
                    yield return Raise(p.Properties.Where(q => size[q] != (q.HasHotel ? 9 : q.Houses)).ToList());
                }
            }
        }

        private IEnumerator OfferLanding(Player p)
        {
            var city = board.GetSquare(p.Position).Property;
            if (city == null || city.IsOwned || p.InJail) yield break;

            int price = game.PriceFor(p, city);
            if (p == me)
            {
                choiceOpen = true;
                dialogs.OfferCity(city, p, price, yes => Pick(yes ? MatchAction.Buy : MatchAction.Pass));
            }
            yield return Decide(p, c => c == MatchAction.Pass || c == MatchAction.Buy && p.CanAfford(price),
                () => ai.ShouldBuy(p, city) ? MatchAction.Buy : MatchAction.Pass, MatchAction.Pass, .6f, Clock.Landing);
            if (city.IsOwned) yield break; // given away at the end of the training lesson

            if (act.Choice == MatchAction.Buy && game.TryBuyCurrentProperty())
            {
                News("bought", p, NameOf(city), -price);
                Sfx.Play("buy");
                yield return GoTo(false);
                yield return room.LookAtBank();
                room.BankerSays("bank_sold");
                yield return room.Pay(p, null, price, true);
                Sync();
                yield return Ui.Wait(.6f);
                yield return room.Wide();
                room.Happy(p, "say_bought", Mood.Proud);
                yield return Ui.Wait(.8f);
            }
            else News("skipped", p, NameOf(city));
        }

        // ---- auction ----------------------------------------------------------------------------

        /// <summary>Carry out the decision if it was to put a city up for auction.</summary>
        private bool Offers(Player p, out Property city)
        {
            char what;
            int square;
            city = null;
            if (!MatchAction.IsProperty(act.Choice, out what, out square) || !MatchAction.IsAuction(what)) return false;
            var lot = board.GetSquare(square).Property;
            if (lot != null && game.StartAuction(p, lot, what)) city = lot;
            return true;
        }

        private IEnumerator RunAuction(Player seller, Property city)
        {
            int turn = game.Players.IndexOf(seller) + 1;
            float kept = game.TurnTimeRemaining; // bidding has a clock of its own
            News("auction_opens", seller, NameOf(city));
            if (seller == me) Panel("");
            if (!Ui.Fast)
            {
                yield return GoTo(false);
                room.BankerSays("bank_auction");
                yield return Ui.Wait(1.1f);
            }
            while (auction.IsRunning)
            {
                var p = game.Players[turn++ % game.Players.Count];
                if (!auction.IsBidding(p) || p == auction.CurrentBidder) continue;
                int least = auction.CurrentBid + GameConfig.AuctionMinIncrement;
                if (!p.CanAfford(least)) { auction.Pass(p); continue; }
                ShowBids(seller, city, p == me, p);
                yield return Decide(p, c => c == MatchAction.OutOfAuction || StepOf(c) > 0, () => ComputerBid(p, city), MatchAction.OutOfAuction, .8f, Clock.Bid);
                int step = StepOf(act.Choice);
                int bid = Mathf.Min(auction.CurrentBid + step, p.Cash);
                if (step == 0 || !auction.PlaceBid(p, bid)) auction.Pass(p);
                else Sfx.Play("bid");
                ShowBids(seller, city, false, null);
            }
            game.SetTurnClock(kept);
            yield return Ui.Wait(.9f);
            dialogs.Close();
            Sfx.Play("gavel");
            var winner = auction.CurrentBidder;
            if (winner == null) News("auction_none", seller, NameOf(city));
            else
            {
                News("auction_won", winner, NameOf(city), -auction.CurrentBid);
                yield return room.Pay(winner, seller, auction.CurrentBid);
                room.Feel(winner, Mood.Proud, 3);
            }
            Sync();
            yield return Ui.Wait(.5f);
        }

        private void ShowBids(Player seller, Property city, bool myTurn, Player waiting)
        {
            if (!Ui.Fast && !dialogs.IsAuction) dialogs.ShowAuction(city, seller, step => Pick(MatchAction.Bid + step), () => Pick(MatchAction.OutOfAuction));
            dialogs.SetBid(auction.CurrentBid, auction.CurrentBidder, myTurn, myTurn || waiting == null ? null : Localization.Format("wait_player", waiting.DisplayName));
        }

        private static int StepOf(string c) => c == "+10" ? 10 : c == "+50" ? 50 : c == "+100" ? 100 : 0;

        private string ComputerBid(Player p, Property city)
        {
            int limit = Mathf.Min(ai.MaxAuctionBid(p, city), p.Cash - 100);
            if (auction.CurrentBid < city.Price / 2 && auction.CurrentBid + 50 <= limit) return "+50";
            return auction.CurrentBid + 10 <= limit ? "+10" : MatchAction.OutOfAuction;
        }

        // ---- replaying what the rules did ----------------------------------------------------------

        private IEnumerator Replay()
        {
            while (game.Events.Count > 0)
            {
                var e = game.Events.Dequeue();
                switch (e.Kind)
                {
                    case GameEventKind.Dice:
                        yield return GoTo(true);
                        yield return boardView.RollDice(e.Die1, e.Die2);
                        News("rolled", e.Player, null, e.Die1 + e.Die2, true);
                        boardView.ShowDice(false);
                        break;
                    case GameEventKind.Move:
                        yield return GoTo(true);
                        yield return boardView.ZoomTo(e.Player, 2);
                        yield return boardView.Walk(e.Player, e.To, e.Backwards);
                        yield return Ui.Wait(.35f);
                        yield return boardView.Zoom(Vector2.zero, 1);
                        break;
                    case GameEventKind.Card:
                        bool closed = false;
                        Sfx.Play("card");
                        string deck = Localization.Get(e.IsLuck ? "luck" : "court");
                        News("drew", e.Player, deck + ": " + Localization.Pick(e.TextAr, e.TextEn), brief: deck);
                        dialogs.ShowCard(e.IsLuck, Localization.Pick(e.TextAr, e.TextEn), () => closed = true);
                        for (float t = 0; t < 3.2f && !closed && !Ui.Fast; t += Time.deltaTime) yield return null;
                        dialogs.Close();
                        break;
                    case GameEventKind.Money:
                        if (e.Player != null) shownCash[e.Player] -= e.Amount;
                        if (e.Other != null) shownCash[e.Other] += e.Amount;
                        if (e.Player == null) { News("got", e.Other, null, e.Amount); Sfx.Play("salary", .8f); }
                        else if (e.Other == me) News("paid_me", e.Player, null, e.Amount);
                        else News("paid_to", e.Player, e.Other == null ? Localization.Get("no_owner") : e.Other.DisplayName, -e.Amount);
                        yield return GoTo(false);
                        yield return room.Pay(e.Player, e.Other, e.Amount);
                        RefreshHud();
                        yield return Ui.Wait(.35f);
                        break;
                    case GameEventKind.Jailed:
                        News("jailed", e.Player);
                        yield return GoTo(true);
                        yield return boardView.Jump(e.Player, e.To);
                        jailed.Add(e.Player);
                        RefreshHud();
                        yield return Ui.Wait(.4f);
                        yield return GoTo(false);
                        room.Unhappy(e.Player, "say_jailed");
                        room.Gloat(e.Player);
                        yield return Ui.Wait(1f);
                        break;
                    case GameEventKind.MissedTurn:
                        yield return GoTo(false);
                        News("missed", e.Player);
                        room.Unhappy(e.Player, "say_missed", Mood.Angry);
                        yield return Ui.Wait(1.3f);
                        RefreshHud();
                        break;
                    case GameEventKind.Power:
                        yield return GoTo(false);
                        News(e.Power == PowerCards.Shield ? "shielded" : "doubled", e.Player, null, e.Amount);
                        yield return ShowPower(e.Player, e.Power);
                        room.Happy(e.Player);
                        RefreshHud();
                        break;
                    case GameEventKind.Bankrupt:
                        News("went_bankrupt", e.Player);
                        room.Leave(e.Player);
                        boardView.Remove(e.Player);
                        yield return GoTo(false);
                        yield return Ui.Wait(1.2f);
                        break;
                }
            }
            Sync();
        }
    }
}
