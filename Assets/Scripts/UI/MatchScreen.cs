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
        private const float HudHeight = 320, PanelHeight = 430;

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
        private RectTransform stage, panel, feed, notice;
        private CanvasGroup boardGroup, roomGroup;
        private Text timer;
        private GameObject mutedMark;
        private class NewsItem { public Player Who; public string Text, Amount; public Color Colour; }
        private readonly List<NewsItem> news = new List<NewsItem>();
        private int newsRows;
        private float newsHeight;
        private readonly HashSet<Player> away = new HashSet<Player>();
        private readonly Dictionary<Player, Text> cashTexts = new Dictionary<Player, Text>(), cityTexts = new Dictionary<Player, Text>();
        private readonly Dictionary<Player, Image> frames = new Dictionary<Player, Image>();
        private readonly Dictionary<Player, int> shownCash = new Dictionary<Player, int>();
        private bool onBoard, canManage;
        private string choice;

        private void Start()
        {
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
            auction.TimerPaused = true;
            game = gameObject.AddComponent<GameManager>();
            game.Initialize(board, bank, dice = gameObject.AddComponent<Dice>(), gameObject.AddComponent<ChanceDeck>(),
                gameObject.AddComponent<CommunityChestDeck>(), auction, gameObject.AddComponent<Trade>());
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
                p.IsAI = seat.IsAI;
                p.AvatarId = Array.IndexOf(MenuScreen.Avatars, seat.Avatar) >= 0 ? seat.Avatar : MenuScreen.Avatars[0];
                p.DisplayName = i == Link.MySeat ? Localization.Get("you")
                    : seat.IsAI ? Localization.Get("computer") + (computers > 1 ? " " + ++computer : "")
                    : seat.Name != "" ? seat.Name : Localization.Get("player") + " " + (i + 1);
                seats.Add(p);
            }
            me = seats[Link.MySeat];
            game.StartMatch(seats, plan.Minutes, plan.BoardSize, plan.Seed);
            foreach (var p in seats) shownCash[p] = p.Cash;
        }

        // ---- layout --------------------------------------------------------------

        private void BuildScreen()
        {
            Ui.Paint(Ui.Fill(transform, "background"), "ui_glow", UITheme.Bg).sprite = null;
            float height = Mathf.Max(1920, ((RectTransform)transform).rect.height);
            float stageHeight = height - HudHeight - PanelHeight;

            stage = Ui.Node(transform, "stage", 0, -HudHeight - stageHeight / 2, 1080, stageHeight, .5f, 1);
            stage.gameObject.AddComponent<RectMask2D>();

            // room (top) with the news strip below it
            const float roomHeight = 730; // 3:2 picture at full width: banker, board, drawer and all chairs visible
            var roomNode = Ui.Node(stage, "room", 0, 0, 1080, stageHeight);
            roomGroup = roomNode.gameObject.AddComponent<CanvasGroup>();
            var window = Ui.Node(roomNode, "window", 0, stageHeight / 2 - roomHeight / 2, 1080, roomHeight);
            window.gameObject.AddComponent<RectMask2D>();
            room = window.gameObject.AddComponent<SceneView>();
            room.Build(seats, 1080, roomHeight, () => dialogs.ShowScores(seats, game.CurrentPlayer));
            newsHeight = stageHeight - roomHeight - 30;
            feed = Ui.Node(roomNode, "news", 0, -stageHeight / 2 + newsHeight / 2 + 10, 1000, newsHeight);
            newsRows = Mathf.Max(2, (int)((newsHeight - 80) / 84));
            DrawNews();

            var boardNode = Ui.Node(stage, "board", 0, 0, 1080, stageHeight);
            boardGroup = boardNode.gameObject.AddComponent<CanvasGroup>();
            boardView = boardNode.gameObject.AddComponent<BoardView>();
            boardView.Build(board, seats);
            boardView.OnTile = sq => { if (sq.Property != null && !dialogs.IsOpen) OpenCity(sq.Property); };
            Show(false);

            BuildHud();
            panel = Ui.Node(transform, "panel", 0, PanelHeight / 2, 1080, PanelHeight, .5f, 0);
            dialogs = Ui.Fill(transform, "dialogs").gameObject.AddComponent<Dialogs>();
            notice = Ui.Node(transform, "notice", 0, -350, 980, 84, .5f, 1);
        }

        private static TextAnchor Lead => Ui.Dir > 0 ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;

        private void BuildHud()
        {
            Ui.IconBtn(transform, "icon_settings", 80, -64, 92, () => dialogs.AskLeave(() => { Link.Leave(); App.Instance.ShowMenu(); }), 0, 1);
            Ui.IconBtn(transform, "icon_sound", -80, -64, 92, () => { Sfx.Muted = !Sfx.Muted; mutedMark.SetActive(Sfx.Muted); }, 1, 1);
            var mark = Ui.Img(transform, "ui_pill", -80, -64, 84, 12, UITheme.Danger, 1, 1);
            mark.transform.localRotation = Quaternion.Euler(0, 0, 45);
            mutedMark = mark.gameObject;
            mutedMark.SetActive(Sfx.Muted);
            Ui.Img(transform, "ui_pill", 0, -64, 300, 80, UITheme.Primary700, .5f, 1);
            timer = Ui.Txt(transform, "", 0, -62, 280, 80, 40, Color.white, TextAnchor.MiddleCenter, true, .5f, 1);

            // Face on the leading side; name, balance and cities in one column beside it.
            int n = seats.Count;
            float w = (1032f - 16 * (n - 1)) / n;
            for (int i = 0; i < n; i++)
            {
                var p = seats[i];
                float x = (516 - w / 2 - i * (w + 16)) * Ui.Dir, y = -212;
                frames[p] = Ui.Img(transform, "ui_card", x, y, w, 178, UITheme.Line, .5f, 1);
                Ui.Clickable(Ui.Img(transform, "ui_card", x, y, w - 12, 166, UITheme.Surface, .5f, 1), () => dialogs.ShowScores(seats, game.CurrentPlayer), false);
                float face = n == 2 ? 132 : n == 3 ? 100 : 72, gap = n == 2 ? 24 : 14;
                float fx = x + (w / 2 - face / 2 - gap) * Ui.Dir;
                Ui.Img(transform, "ui_circle", fx, y, face + 10, face + 10, UITheme.Players[p.SeatIndex], .5f, 1);
                LiveFace.Make(transform, p.AvatarId, fx, y, face, .5f, 1);
                float tw = w - face - gap * 2.5f - 12, tx = x + (w / 2 - gap * 1.7f - face - tw / 2) * Ui.Dir;
                Ui.Txt(transform, p.DisplayName, tx, y + 50, tw, 40, n == 2 ? 30 : n == 3 ? 24 : 22, UITheme.InkMuted, Lead, true, .5f, 1);
                float icon = n == 2 ? 46 : n == 3 ? 32 : 0;
                if (icon > 0) Ui.Img(transform, "icon_coin", tx + (tw - icon) / 2 * Ui.Dir, y + 1, icon, icon, null, .5f, 1);
                cashTexts[p] = Ui.Txt(transform, "", tx - (icon > 0 ? icon / 2 + 4 : 0) * Ui.Dir, y + 2, tw - (icon > 0 ? icon + 8 : 0), 60, n == 2 ? 48 : n == 3 ? 36 : 32, UITheme.Primary600, Lead, true, .5f, 1);
                cityTexts[p] = Ui.Txt(transform, "", tx, y - 50, tw, 40, n == 2 ? 26 : 22, UITheme.InkMuted, Lead, false, .5f, 1);
            }
            RefreshHud();
        }

        private void RefreshHud()
        {
            foreach (var p in seats)
            {
                Ui.Set(cashTexts[p], p.IsBankrupt ? "-" : Localization.Number(shownCash[p]));
                Ui.Set(cityTexts[p], p.IsBankrupt ? Localization.Get("bankrupt") : p.InJail ? Localization.Get("in_jail") : Localization.Get("cities") + ": " + p.Properties.Count);
                frames[p].color = p == game.CurrentPlayer && game.MatchRunning ? UITheme.Gold500 : UITheme.Line;
            }
            room.Refresh(p => shownCash[p]);
        }

        /// <summary>Show the true balances and buildings, after anything that emits no event.</summary>
        private void Sync()
        {
            foreach (var p in seats) shownCash[p] = p.Cash;
            RefreshHud();
            boardView.RefreshBuildings();
        }

        private void Update()
        {
            if (timer == null) return;
            int s = Mathf.CeilToInt(game.MatchTimeRemaining);
            string text = game.TimeExpired ? Localization.Get("last_round") : s / 60 + ":" + (s % 60).ToString("00");
            if (choiceOpen && !game.TimeExpired && game.TurnTimeRemaining < 15) text = Mathf.Max(0, Mathf.CeilToInt(game.TurnTimeRemaining)).ToString();
            timer.color = choiceOpen && game.TurnTimeRemaining < 15 ? UITheme.Gold500 : Color.white;
            if (text != timerShown) Ui.Set(timer, timerShown = text);
            if (Link.Online) WatchTheRoom();
        }
        private string timerShown, problemShown;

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
        private void News(string key, Player who, string detail = null, int amount = 0, bool plain = false, bool sayYou = true)
        {
            news.Insert(0, new NewsItem
            {
                Who = who,
                Text = Localization.Format(sayYou && who == me ? key + "_you" : key, who == null ? "" : who.DisplayName, detail),
                Amount = amount == 0 ? null : plain ? amount.ToString() : (amount > 0 ? "+" : "-") + Localization.Number(Math.Abs(amount)),
                Colour = plain ? UITheme.Primary600 : amount > 0 ? UITheme.Success : UITheme.Danger
            });
            if (news.Count > newsRows) news.RemoveAt(newsRows);
            if (!Ui.Fast) DrawNews();
        }

        private void DrawNews()
        {
            Ui.Clear(feed);
            int d = Ui.Dir;
            Ui.Card(feed, 0, 0, 1000, newsHeight - 20);
            Ui.Txt(feed, Localization.Get("latest"), 0, newsHeight / 2 - 44, 920, 44, UITheme.Caption + 2, UITheme.InkMuted, Lead, true);
            if (news.Count == 0) Ui.Txt(feed, Localization.Get("no_news"), 0, -20, 860, 100, UITheme.Body, UITheme.InkMuted);
            float row = (newsHeight - 100) / newsRows;
            for (int i = 0; i < news.Count; i++)
            {
                var item = news[i];
                float y = newsHeight / 2 - 76 - row * (i + .5f);
                if (i == 0) Ui.Img(feed, "ui_tile", 0, y, 960, row - 6, UITheme.Primary50);
                if (item.Who != null)
                {
                    Ui.Img(feed, "ui_circle", 430 * d, y, 64, 64, UITheme.Players[item.Who.SeatIndex]);
                    Ui.Img(feed, "face_" + item.Who.AvatarId, 430 * d, y, 58, 58);
                }
                Ui.Txt(feed, item.Text, 75 * d, y + 1, 600, 60, 31, i == 0 ? UITheme.Ink : UITheme.InkMuted, Lead, i == 0);
                if (item.Amount == null) continue;
                Ui.Img(feed, "ui_pill", -385 * d, y, 160, 54, item.Colour);
                Ui.Txt(feed, item.Amount, -385 * d, y + 1, 150, 54, 30, Color.white, TextAnchor.MiddleCenter, true);
            }
        }

        // ---- table and board views ---------------------------------------------------

        private void Show(bool boardOnTop)
        {
            onBoard = boardOnTop;
            boardGroup.alpha = boardOnTop ? 1 : 0;
            roomGroup.alpha = boardOnTop ? 0 : 1;
            boardGroup.blocksRaycasts = boardOnTop;
            roomGroup.blocksRaycasts = !boardOnTop;
        }

        private IEnumerator GoTo(bool toBoard)
        {
            if (onBoard == toBoard) yield break;
            boardGroup.blocksRaycasts = toBoard;
            roomGroup.blocksRaycasts = !toBoard;
            onBoard = toBoard;
            var inner = (RectTransform)boardGroup.transform;
            // The board grows out of the table and shrinks back into it.
            yield return Ui.Tween(.42f, Ui.InOut, k =>
            {
                float v = toBoard ? k : 1 - k, s = .45f + .55f * v;
                boardGroup.alpha = Mathf.Clamp01(v * 1.6f);
                roomGroup.alpha = 1 - v;
                inner.localScale = new Vector3(s, s, 1);
            });
        }

        // ---- decisions ----------------------------------------------------------------

        private bool choiceOpen, reopen;
        private Property lastManaged;
        private MatchAction act; // the decision that Decide just delivered

        private void Pick(string value) { if (choiceOpen) choice = value; }

        /// <summary>
        /// Wait for the next decision of the match. On the host it is made here:
        /// by the person holding the phone, by the computer, or by a request from
        /// another phone. Everywhere else it arrives through the link.
        /// </summary>
        private IEnumerator Decide(Player p, Func<string, bool> allowed, Func<string> computer, string onTimeout, float think = 0, bool newClock = true)
        {
            const float Patience = 12; // for a phone that is still showing the last move
            bool mine = p == me, asked = false, decidedHere = false;
            float waited = 0;
            choice = null;
            choiceOpen = mine;
            if (newClock) game.RestartTurnClock();
            while (true)
            {
                if (Link.MustReplay) yield return StartOver();
                if (Link.TryNext(out act)) break;
                CatchUp(false);
                string c = null;
                bool late = game.TurnTimeRemaining <= 0;
                if (Link.IsHost)
                {
                    if (p.IsAI || Link.IsAway(p.SeatIndex)) { if (waited >= think) c = computer(); }
                    else if (mine) c = choice ?? (late ? onTimeout : null);
                    else if (!Link.TryRequest(p.SeatIndex, Link.Position, out c) || !allowed(c)) c = game.TurnTimeRemaining < -Patience ? onTimeout : null;
                    if (c != null)
                    {
                        Link.Commit(new MatchAction
                        {
                            Choice = c,
                            Seed = c == MatchAction.Roll || c == MatchAction.StayInJail ? MatchAction.NewSeed() : 0,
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
                    Link.Request(Link.Position, choice ?? onTimeout);
                    asked = true;
                    choiceOpen = false;
                    dialogs.Close();
                    Panel(Localization.Get("sent"));
                }
                waited += Time.deltaTime;
                yield return null;
            }
            choiceOpen = canManage = false;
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
            News(what == 'h' || what == 't' ? "built_in" : what == 'x' ? "sold_in" : what == 'm' ? "mortgaged_it" : "freed_it", p, NameOf(city), p.Cash - before);
            Sfx.Play("coin");
            lastManaged = city;
            reopen = p == me;
            Sync();
            return true;
        }

        private static string NameOf(Property p) => Localization.Pick(p.NameAr, p.NameEn);

        /// <summary>Ask until the answer is not about a property.</summary>
        private IEnumerator AskMain(Player p, string status, object[] button, string main, string computer, float think)
        {
            bool first = true;
            do
            {
                if (p == me)
                {
                    canManage = true;
                    Panel(status, button);
                    if (reopen) OpenCity(lastManaged);
                    reopen = false;
                }
                yield return Decide(p, c => c == main || CanManage(p, c), () => computer, main, think, first);
                first = false;
            }
            while (Manage(p));
            if (p == me) Panel(status);
        }

        private void Panel(string status, params object[][] buttons) // { key, value, colour, icon }
        {
            Ui.Clear(panel);
            if (status != "")
            {
                Ui.Img(panel, "ui_pill", 0, 162, Mathf.Clamp(150 + status.Length * 24, 320, 960), 72, UITheme.Primary50);
                Ui.Txt(panel, status, 0, 164, 940, 60, UITheme.H3, UITheme.Primary700, TextAnchor.MiddleCenter, true);
            }
            float w = buttons.Length <= 1 ? 620 : (1000f - 20 * (buttons.Length - 1)) / buttons.Length;
            for (int i = 0; i < buttons.Length; i++)
            {
                var b = buttons[i];
                string value = (string)b[1];
                Ui.Btn(panel, Localization.Get((string)b[0]), (buttons.Length - 1) * (w + 20) / 2 * Ui.Dir - i * (w + 20) * Ui.Dir, 48, w, 132, (Color)b[2], () => Pick(value), (string)b[3]);
            }
            Ui.Btn(panel, Localization.Get("my_cities"), 252 * Ui.Dir, -110, 480, 104, UITheme.Surface, () => dialogs.ShowMyCities(me, OpenCity), "icon_house", .5f, .5f, UITheme.Primary700);
            Ui.Btn(panel, Localization.Get("scores"), -252 * Ui.Dir, -110, 480, 104, UITheme.Surface, () => dialogs.ShowScores(seats, game.CurrentPlayer), "icon_trophy", .5f, .5f, UITheme.Primary700);
        }

        private static object[] Option(string key, string value, Color colour, string icon = null) => new object[] { key, value, colour, icon };

        private void OpenCity(Property p) =>
            dialogs.ShowCity(p, me, game, bank, canManage, what => Pick(what.ToString() + board.Squares.First(q => q.Property == p).Index));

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
                game.EndTurn();
            }
            CatchUp(false);
            yield return GoTo(false);
            var winner = game.Winner ?? game.Players.OrderByDescending(p => p.NetWorth()).First();
            Sync();
            Sfx.Play("win");
            Panel("");
            room.Spotlight(winner);
            room.Happy(winner, "say_win");
            yield return Ui.Wait(1.6f);
            dialogs.ShowWinner(seats, winner, winner == me, Link.Online ? "back_to_room" : "play_again",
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

            if (p.InJail) yield return LeaveJailEarly(p);

            bool again = false;
            while (game.CanRoll && game.CurrentPlayer == p)
            {
                if (act == null || act.Choice != MatchAction.StayInJail || !p.InJail || again)
                    yield return AskMain(p, again ? Localization.Get("roll_again") : status,
                        Option("roll_dice", MatchAction.Roll, UITheme.Primary600, "icon_dice"), MatchAction.Roll, MatchAction.Roll, .6f);
                act = null;
                game.RollDice();
                yield return Replay();
                if (p.IsBankrupt || !game.MatchRunning) yield break;
                yield return OfferLanding(p);
                again = true;
                if (game.CanRoll && !Ui.Fast) { yield return GoTo(false); room.Happy(p, "say_double"); }
            }

            yield return AskMain(p, status, Option("end_turn", MatchAction.End, UITheme.Success), MatchAction.End, MatchAction.AutoBuild, .3f);
            if (act.Choice == MatchAction.AutoBuild)
            {
                int before = p.Cash;
                ai.BuildPhase(p);
                if (p.Cash != before) { News("built", p, null, p.Cash - before); Sync(); yield return Ui.Wait(.7f); }
            }
        }

        private IEnumerator LeaveJailEarly(Player p)
        {
            bool canPay = p.CanAfford(GameConfig.JailFine), hasCard = p.GetOutOfJailFreeCards > 0;
            if (p == me)
            {
                var options = new List<object[]> { Option("roll_dice", MatchAction.StayInJail, UITheme.Primary600, "icon_dice") };
                if (canPay) options.Add(Option("pay_fine", MatchAction.PayFine, UITheme.Success));
                if (hasCard) options.Add(Option("use_card", MatchAction.UseCard, UITheme.Gold600));
                Panel(Localization.Get("in_jail"), options.ToArray());
            }
            yield return Decide(p, c => c == MatchAction.StayInJail || c == MatchAction.PayFine && canPay || c == MatchAction.UseCard && hasCard,
                () => hasCard ? MatchAction.UseCard : p.Cash > 500 ? MatchAction.PayFine : MatchAction.StayInJail, MatchAction.StayInJail, .5f);

            if (act.Choice == MatchAction.PayFine && game.PayJailFine() || act.Choice == MatchAction.UseCard && game.UseJailFreeCard())
            {
                News("left_jail", p);
                yield return Replay();
            }
        }

        private IEnumerator OfferLanding(Player p)
        {
            var city = board.GetSquare(p.Position).Property;
            if (city == null || city.IsOwned || p.InJail) yield break;

            if (p == me)
            {
                choiceOpen = true;
                dialogs.OfferCity(city, p, yes => Pick(yes ? MatchAction.Buy : MatchAction.Pass));
            }
            yield return Decide(p, c => c == MatchAction.Pass || c == MatchAction.Buy && p.CanAfford(city.Price),
                () => ai.ShouldBuy(p, city) ? MatchAction.Buy : MatchAction.Pass, MatchAction.Pass, .6f);

            if (act.Choice == MatchAction.Buy && game.TryBuyCurrentProperty())
            {
                News("bought", p, NameOf(city), -city.Price);
                Sfx.Play("buy");
                yield return GoTo(false);
                yield return room.LookAtBank();
                room.BankerSays("bank_sold");
                yield return room.Pay(p, null);
                Sync();
                yield return Ui.Wait(.6f);
                yield return room.Wide();
                room.Happy(p, "say_bought");
                yield return Ui.Wait(.8f);
            }
            else yield return RunAuction(city);
        }

        // ---- auction ----------------------------------------------------------------------------

        private IEnumerator RunAuction(Property city)
        {
            game.DeclineToBuy();
            if (!auction.IsRunning) yield break;
            int turn = game.Players.IndexOf(game.CurrentPlayer);
            while (auction.IsRunning)
            {
                var p = game.Players[turn++ % game.Players.Count];
                if (!auction.IsBidding(p) || p == auction.CurrentBidder) continue;
                int least = auction.CurrentBid + GameConfig.AuctionMinIncrement;
                if (!p.CanAfford(least)) { auction.Pass(p); continue; }
                bool mine = p == me;
                if (!dialogs.IsAuction && !Ui.Fast) dialogs.ShowAuction(city, step => Pick(MatchAction.Bid + step), () => Pick(MatchAction.OutOfAuction));
                dialogs.SetBid(auction.CurrentBid, auction.CurrentBidder, mine, mine ? null : Localization.Format("wait_player", p.DisplayName));
                yield return Decide(p, c => c == MatchAction.OutOfAuction || StepOf(c) > 0, () => ComputerBid(p, city), MatchAction.OutOfAuction, .8f);
                int step = StepOf(act.Choice);
                int bid = Mathf.Min(auction.CurrentBid + step, p.Cash);
                if (step == 0 || !auction.PlaceBid(p, bid)) auction.Pass(p);
                else
                {
                    Sfx.Play("coin");
                    // Everyone else is already out: the bid wins.
                    if (game.Players.Count(auction.IsBidding) == 1) auction.Close();
                }
                if (!Ui.Fast && !dialogs.IsAuction) dialogs.ShowAuction(city, s => Pick(MatchAction.Bid + s), () => Pick(MatchAction.OutOfAuction));
                dialogs.SetBid(auction.CurrentBid, auction.CurrentBidder, false, null);
            }
            yield return Ui.Wait(.9f);
            dialogs.Close();
            if (city.Owner != null) News("auction_won", city.Owner, NameOf(city), -auction.CurrentBid);
            else News("auction_none", null, NameOf(city));
            Sync();
            yield return Ui.Wait(.5f);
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
                        dialogs.ShowCard(e.IsChance, Localization.Pick(e.TextAr, e.TextEn), () => closed = true);
                        for (float t = 0; t < 3.2f && !closed && !Ui.Fast; t += Time.deltaTime) yield return null;
                        dialogs.Close();
                        break;
                    case GameEventKind.Money:
                        if (e.Player != null) shownCash[e.Player] -= e.Amount;
                        if (e.Other != null) shownCash[e.Other] += e.Amount;
                        if (e.Player == null) News("got", e.Other, null, e.Amount);
                        else if (e.Other == me) News("paid_me", e.Player, null, e.Amount);
                        else News("paid_to", e.Player, e.Other == null ? Localization.Get("no_owner") : e.Other.DisplayName, -e.Amount);
                        yield return GoTo(false);
                        yield return room.Pay(e.Player, e.Other);
                        RefreshHud();
                        yield return Ui.Wait(.35f);
                        break;
                    case GameEventKind.Jailed:
                        News("jailed", e.Player);
                        yield return GoTo(true);
                        yield return boardView.Jump(e.Player, e.To);
                        RefreshHud();
                        yield return Ui.Wait(.4f);
                        yield return GoTo(false);
                        room.Unhappy(e.Player, "say_jailed");
                        yield return Ui.Wait(1f);
                        break;
                    case GameEventKind.StayInJail:
                        News("stays", e.Player);
                        yield return Ui.Wait(.6f);
                        break;
                    case GameEventKind.LeftJail:
                        News("left_jail", e.Player);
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
