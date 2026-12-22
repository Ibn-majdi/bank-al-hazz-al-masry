using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace BankAlHazz.UI
{
    /// <summary>
    /// Plays one solo match. The rules decide everything instantly; this replays
    /// the resulting events with motion, asks the player, and moves the computer.
    /// </summary>
    public class MatchScreen : MonoBehaviour
    {
        private const float HudHeight = 320, PanelHeight = 430;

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
        private RectTransform stage, panel, feed;
        private CanvasGroup boardGroup, roomGroup;
        private Text timer;
        private GameObject mutedMark;
        private readonly List<Text> feedLines = new List<Text>();
        private readonly List<string> news = new List<string>();
        private readonly Dictionary<Player, Text> cashTexts = new Dictionary<Player, Text>(), cityTexts = new Dictionary<Player, Text>();
        private readonly Dictionary<Player, Image> frames = new Dictionary<Player, Image>();
        private readonly Dictionary<Player, int> shownCash = new Dictionary<Player, int>();
        private bool onBoard, canManage;
        private string choice;

        private void Start()
        {
            StartGame();
            BuildScreen();
            StartCoroutine(Play());
        }

        private void StartGame()
        {
            var setup = App.Instance.Setup;
            board = gameObject.AddComponent<Board>();
            bank = gameObject.AddComponent<Bank>();
            auction = gameObject.AddComponent<Auction>();
            auction.TimerPaused = true;
            game = gameObject.AddComponent<GameManager>();
            game.Initialize(board, bank, gameObject.AddComponent<Dice>(), gameObject.AddComponent<ChanceDeck>(),
                gameObject.AddComponent<CommunityChestDeck>(), auction, gameObject.AddComponent<Trade>());
            game.ExternalTurnControl = true;
            ai = gameObject.AddComponent<AIManager>();
            ai.Initialize(game, board, bank);

            seats = new List<Player>();
            for (int i = 0; i <= setup.Opponents; i++)
            {
                var p = gameObject.AddComponent<Player>();
                p.SeatIndex = i;
                p.PlayerId = "seat" + i;
                p.IsAI = i > 0;
                p.AvatarId = MenuScreen.Avatars[(setup.Avatar + i) % 4];
                p.DisplayName = i == 0 ? Localization.Get("you") : Localization.Get("computer") + (setup.Opponents > 1 ? " " + i : "");
                seats.Add(p);
            }
            me = seats[0];
            game.StartMatch(seats, setup.Minutes, setup.BoardSize);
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
            float feedHeight = stageHeight - roomHeight - 30;
            feed = Ui.Node(roomNode, "news", 0, -stageHeight / 2 + feedHeight / 2 + 10, 1000, feedHeight);
            Ui.Card(feed, 0, 0, 1000, feedHeight - 20);
            int rows = Mathf.Max(3, (int)(feedHeight / 84));
            for (int i = 0; i < rows; i++)
                feedLines.Add(Ui.Txt(feed, "", 0, feedHeight / 2 - 56 - i * (feedHeight - 50) / rows, 940, 60, 32, i == 0 ? UITheme.Ink : UITheme.InkMuted, TextAnchor.MiddleCenter, i == 0));

            var boardNode = Ui.Node(stage, "board", 0, 0, 1080, stageHeight);
            boardGroup = boardNode.gameObject.AddComponent<CanvasGroup>();
            boardView = boardNode.gameObject.AddComponent<BoardView>();
            boardView.Build(board, seats);
            boardView.OnTile = sq => { if (sq.Property != null && !dialogs.IsOpen) OpenCity(sq.Property); };
            Show(false);

            BuildHud();
            panel = Ui.Node(transform, "panel", 0, PanelHeight / 2, 1080, PanelHeight, .5f, 0);
            dialogs = Ui.Fill(transform, "dialogs").gameObject.AddComponent<Dialogs>();
        }

        private void BuildHud()
        {
            Ui.IconBtn(transform, "icon_settings", 80, -64, 92, () => dialogs.AskLeave(() => App.Instance.ShowMenu()), 0, 1);
            Ui.IconBtn(transform, "icon_sound", -80, -64, 92, () => { Sfx.Muted = !Sfx.Muted; mutedMark.SetActive(Sfx.Muted); }, 1, 1);
            var mark = Ui.Img(transform, "ui_pill", -80, -64, 84, 12, UITheme.Danger, 1, 1);
            mark.transform.localRotation = Quaternion.Euler(0, 0, 45);
            mutedMark = mark.gameObject;
            mutedMark.SetActive(Sfx.Muted);
            Ui.Img(transform, "ui_pill", 0, -64, 300, 80, UITheme.Primary700, .5f, 1);
            timer = Ui.Txt(transform, "", 0, -62, 280, 80, 40, Color.white, TextAnchor.MiddleCenter, true, .5f, 1);

            int n = seats.Count;
            float w = (1032f - 16 * (n - 1)) / n;
            bool slim = n > 2;
            for (int i = 0; i < n; i++)
            {
                var p = seats[i];
                float x = (516 - w / 2 - i * (w + 16)) * Ui.Dir, y = -212;
                frames[p] = Ui.Img(transform, "ui_card", x, y, w, 178, UITheme.Line, .5f, 1);
                Ui.Clickable(Ui.Img(transform, "ui_card", x, y, w - 12, 166, UITheme.Surface, .5f, 1), () => dialogs.ShowScores(seats, game.CurrentPlayer), false);
                float face = slim ? 88 : 128, fx = x + (w / 2 - face / 2 - 18) * Ui.Dir, fy = slim ? y + 28 : y;
                Ui.Img(transform, "ui_circle", fx, fy, face + 10, face + 10, UITheme.Players[p.SeatIndex], .5f, 1);
                Ui.Img(transform, "face_" + p.AvatarId, fx, fy, face, face, null, .5f, 1);
                float tw = w - face - (slim ? 30 : 56), tx = x - (face / 2 + 10) * Ui.Dir;
                string name = slim && p.IsAI ? Localization.Pick("كمبيوتر ", "AI ") + p.SeatIndex : p.DisplayName;
                Ui.Txt(transform, name, tx, y + (slim ? 48 : 50), tw, 40, slim ? 22 : 30, UITheme.InkMuted, TextAnchor.MiddleCenter, true, .5f, 1);
                cashTexts[p] = Ui.Txt(transform, "", tx, y + (slim ? 8 : 2), tw, 60, slim ? 34 : 48, UITheme.Primary600, TextAnchor.MiddleCenter, true, .5f, 1);
                cityTexts[p] = Ui.Txt(transform, "", slim ? x : tx, y - 54, slim ? w - 30 : tw, 40, slim ? 22 : 26, UITheme.InkMuted, TextAnchor.MiddleCenter, false, .5f, 1);
            }
            RefreshHud();
        }

        private void RefreshHud()
        {
            foreach (var p in seats)
            {
                Ui.Set(cashTexts[p], p.IsBankrupt ? "-" : shownCash[p].ToString("N0", System.Globalization.CultureInfo.InvariantCulture));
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
        }
        private string timerShown;

        private void News(string text)
        {
            news.Insert(0, text);
            for (int i = 0; i < feedLines.Count; i++) Ui.Set(feedLines[i], i < news.Count ? news[i] : "");
        }

        /// <summary>News about the human is written to them: "you bought", not "you buys".</summary>
        private string Say(string key, Player who, object a = null, object b = null) =>
            Localization.Format(who == me ? key + "_you" : key, who.DisplayName, a, b);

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

        // ---- asking the player ----------------------------------------------------------

        private bool choiceOpen;

        private void Pick(string value) { if (choiceOpen) choice = value; }

        private IEnumerator Ask(string onTimeout)
        {
            choice = null;
            choiceOpen = true;
            game.RestartTurnClock();
            while (choice == null)
            {
                if (game.TurnTimeRemaining <= 0) { choice = onTimeout; dialogs.Close(); }
                else yield return null;
            }
            choiceOpen = false;
        }

        private void Panel(string status, params object[][] buttons) // { key, value, colour, icon }
        {
            Ui.Clear(panel);
            Ui.Txt(panel, status, 0, 160, 1000, 60, UITheme.H3, UITheme.Primary700, TextAnchor.MiddleCenter, true);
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

        private void OpenCity(Property p) => dialogs.ShowCity(p, me, game, bank, canManage, Sync);

        // ---- the match ----------------------------------------------------------------------

        private IEnumerator Play()
        {
            Panel(Localization.Get("start_match"));
            yield return Ui.Wait(.8f);
            while (game.MatchRunning)
            {
                var p = game.CurrentPlayer;
                yield return Turn(p);
                if (!game.MatchRunning) break;
                if (me.IsBankrupt) break;
                game.EndTurn();
            }
            yield return GoTo(false);
            var winner = game.Winner ?? game.Players.OrderByDescending(p => p.NetWorth()).First();
            Sync();
            Sfx.Play(Sfx.Win);
            Panel("");
            dialogs.ShowWinner(seats, winner, winner == me, () => App.Instance.ShowMatch(), () => App.Instance.ShowMenu());
        }

        private IEnumerator Turn(Player p)
        {
            bool human = p == me;
            yield return GoTo(false);
            room.Spotlight(p);
            RefreshHud();
            string status = human ? Localization.Get("your_turn") : Localization.Format("turn_of", p.DisplayName);
            if (!human) { Panel(status); yield return Ui.Wait(.9f); }

            if (p.InJail) yield return LeaveJailEarly(p, human);

            bool again = false;
            while (game.CanRoll && game.CurrentPlayer == p)
            {
                if (human)
                {
                    canManage = true;
                    Panel(again ? Localization.Get("roll_again") : status, Option("roll_dice", "roll", UITheme.Primary600, "icon_dice"));
                    yield return Ask("roll");
                    canManage = false;
                    dialogs.Close();
                    Panel(status);
                }
                else if (again) yield return Ui.Wait(.5f);

                game.RollDice();
                yield return Replay();
                if (p.IsBankrupt || !game.MatchRunning) yield break;
                yield return OfferLanding(p, human);
                again = true;
            }

            if (human)
            {
                canManage = true;
                Panel(status, Option("end_turn", "end", UITheme.Success));
                yield return Ask("end");
                canManage = false;
                dialogs.Close();
            }
            else
            {
                int before = p.Cash;
                ai.BuildPhase(p);
                if (p.Cash != before) { News(Say("built", p)); Sync(); yield return Ui.Wait(.7f); }
            }
        }

        private IEnumerator LeaveJailEarly(Player p, bool human)
        {
            string answer = "stay";
            if (human)
            {
                var options = new List<object[]> { Option("roll_dice", "stay", UITheme.Primary600, "icon_dice") };
                if (p.CanAfford(GameConfig.JailFine)) options.Add(Option("pay_fine", "pay", UITheme.Success));
                if (p.GetOutOfJailFreeCards > 0) options.Add(Option("use_card", "card", UITheme.Gold600));
                Panel(Localization.Get("in_jail"), options.ToArray());
                yield return Ask("stay");
                answer = choice;
            }
            else if (p.GetOutOfJailFreeCards > 0) answer = "card";
            else if (p.Cash > 500) answer = "pay";

            if (answer == "pay" && game.PayJailFine() || answer == "card" && game.UseJailFreeCard())
            {
                News(Say("left_jail", p));
                yield return Replay();
            }
        }

        private IEnumerator OfferLanding(Player p, bool human)
        {
            var city = board.GetSquare(p.Position).Property;
            if (city == null || city.IsOwned || p.InJail) yield break;

            bool buy;
            if (human)
            {
                dialogs.OfferCity(city, p, yes => Pick(yes ? "buy" : "pass"));
                yield return Ask("pass");
                buy = choice == "buy";
                dialogs.Close();
            }
            else
            {
                buy = ai.ShouldBuy(p, city);
                yield return Ui.Wait(.6f);
            }

            if (buy && game.TryBuyCurrentProperty())
            {
                News(Say("bought", p, Localization.Pick(city.NameAr, city.NameEn)));
                yield return GoTo(false);
                yield return room.LookAtBank();
                yield return room.Pay(p, null);
                Sync();
                yield return Ui.Wait(.4f);
                yield return room.Wide();
            }
            else yield return RunAuction(city);
        }

        // ---- auction ----------------------------------------------------------------------------

        private IEnumerator RunAuction(Property city)
        {
            game.DeclineToBuy();
            if (!auction.IsRunning) yield break;
            dialogs.ShowAuction(city, me, step => Pick(step.ToString()), () => Pick("out"));
            dialogs.SetBid(0, null, false);
            var limits = game.Players.ToDictionary(p => p, p => p.IsAI ? Mathf.Min(ai.MaxAuctionBid(p, city), p.Cash - 100) : 0);
            int turn = game.Players.IndexOf(game.CurrentPlayer);
            while (auction.IsRunning)
            {
                var p = game.Players[turn++ % game.Players.Count];
                if (!auction.IsBidding(p) || p == auction.CurrentBidder) continue;
                int bid = 0;
                if (p.IsAI)
                {
                    yield return Ui.Wait(.8f);
                    int step = auction.CurrentBid < city.Price / 2 ? 50 : 10;
                    bid = auction.CurrentBid + step;
                    if (bid > limits[p]) bid = auction.CurrentBid + GameConfig.AuctionMinIncrement;
                    if (bid > limits[p]) bid = 0;
                }
                else if (p.CanAfford(auction.CurrentBid + GameConfig.AuctionMinIncrement))
                {
                    dialogs.SetBid(auction.CurrentBid, auction.CurrentBidder, true);
                    yield return Ask("out");
                    if (choice != "out") bid = Mathf.Min(auction.CurrentBid + int.Parse(choice), p.Cash);
                }
                if (bid == 0 || !auction.PlaceBid(p, bid)) auction.Pass(p);
                else
                {
                    Sfx.Play(Sfx.Coin);
                    // Everyone else is already out: the bid wins.
                    if (game.Players.Count(auction.IsBidding) == 1) { dialogs.SetBid(bid, p, false); auction.Close(); }
                }
                if (auction.IsRunning) dialogs.SetBid(auction.CurrentBid, auction.CurrentBidder, false);
            }
            yield return Ui.Wait(.7f);
            dialogs.Close();
            string name = Localization.Pick(city.NameAr, city.NameEn);
            News(city.Owner != null ? Say("auction_won", city.Owner, name) : Localization.Format("auction_none", name));
            Sync();
            yield return Ui.Wait(.5f);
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
                        News(Say("rolled", e.Player, e.Die1 + e.Die2));
                        boardView.ShowDice(false);
                        break;
                    case GameEventKind.Move:
                        yield return GoTo(true);
                        yield return boardView.ZoomTo(e.Player, 1.7f);
                        yield return boardView.Walk(e.Player, e.To, e.Backwards);
                        yield return Ui.Wait(.35f);
                        yield return boardView.Zoom(Vector2.zero, 1);
                        break;
                    case GameEventKind.Card:
                        bool closed = false;
                        dialogs.ShowCard(e.IsChance, Localization.Pick(e.TextAr, e.TextEn), () => closed = true);
                        for (float t = 0; t < 3.2f && !closed; t += Time.deltaTime) yield return null;
                        dialogs.Close();
                        break;
                    case GameEventKind.Money:
                        if (e.Player != null) shownCash[e.Player] -= e.Amount;
                        if (e.Other != null) shownCash[e.Other] += e.Amount;
                        News(e.Player == null ? Say("got", e.Other, e.Amount)
                            : Say("paid_to", e.Player, e.Amount, e.Other == null ? Localization.Get("no_owner") : e.Other.DisplayName));
                        yield return GoTo(false);
                        yield return room.Pay(e.Player, e.Other);
                        RefreshHud();
                        yield return Ui.Wait(.35f);
                        break;
                    case GameEventKind.Jailed:
                        News(Say("jailed", e.Player));
                        yield return GoTo(true);
                        yield return boardView.Jump(e.Player, e.To);
                        RefreshHud();
                        yield return Ui.Wait(.6f);
                        break;
                    case GameEventKind.StayInJail:
                        News(Say("stays", e.Player));
                        yield return Ui.Wait(.6f);
                        break;
                    case GameEventKind.LeftJail:
                        News(Say("left_jail", e.Player));
                        RefreshHud();
                        break;
                    case GameEventKind.Bankrupt:
                        News(Say("went_bankrupt", e.Player));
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
