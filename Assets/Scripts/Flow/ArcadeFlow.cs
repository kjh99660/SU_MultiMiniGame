using System;
using System.Collections.Generic;

public enum ArcadePhase
{
    Idle,
    // 관문 소개. 4.4초 또는 행동 키로 넘어간다. 입장권이 있으면 W/↑로 연습
    Intro,
    Practice,
    Countdown,
    Play,
    // 결과가 나온 뒤의 반응과 문 닫힘
    Reaction,
    // 결과를 흐름 이벤트로 넘기고 처리를 기다린다.
    Closing,
    Payout,
    Shop,
    Event,
    Receipt,
    Finisher,
    FinalBlow,
    Victory,
    Defeat
}

// 아케이드 원정 진행. 프로토타입 HTML의 HellRun을 옮겼다. GameFlowSystem이 소유한다.
// 관문 3개(배치가 겹치지 않게 무작위) → 최종전 「마녀의 역류」. 공용 체력 3, 시작 금화 4, 돋보기 1개
// - 관문 돌파: 점수와 금화를 받고, 1·2번째 관문 뒤에는 상점 또는 길목 이벤트(순서는 무작위)
// - 관문 실패: 체력 −1 후 같은 관문 재도전. 체력이 0이면 원정 종료
// - 최종전 돌파: 둘이 함께 마지막 일격(1P SPACE, 2P ENTER) → 지옥성 함락
// 화면 UI가 없어서 상점·이벤트·결과는 로그로 보여 주고, 커서는 1P A·D(W·S), 2P ←→(↑↓), 확정은 행동 키다.
// 다음 관문이 필요하면 ArcadeRoomRequestedEvent, 관문 결과는 MinigameFinishedEvent, 새 원정은 RunStartRequestedEvent를 발행한다.
public sealed class ArcadeFlow
{
    public const int StageCount = 3;
    public const int BossStage = 4;
    // GameRunHelper의 아케이드 맵 번호
    public const int StageRoom = 3;
    public const int BossRoom = 4;

    private const float IntroTime = 4.4f;
    private const float CountdownTime = 3f;
    private const float ReactionTime = 1.46f + 0.67f;

    private enum ReceiptNext
    {
        Retry,
        NextRoom
    }

    private sealed class Branch
    {
        public string Name;
        public string Detail;
        public int Cost;
        public Func<string> Result;
    }

    private static int _best;

    private Random _random;
    private GameFlowSystem _flow;

    public ArcadePhase Phase = ArcadePhase.Idle;
    public int Stage;
    public int Hp;
    public int MaxHp = 3;
    public int Cleared;
    public int Coins;
    public int Score;
    public int Combo;
    public float Mult = 1f;
    public int Fails;
    public readonly List<ArcadeItem> Relics = new List<ArcadeItem>();
    public readonly List<ArcadeItem> Boosters = new List<ArcadeItem>();
    public readonly ArcadeGame[] Route = new ArcadeGame[StageCount];
    // 관문 뒤의 방문지. 1번째, 2번째 관문 뒤
    private readonly string[] _visits = new string[2];
    public int RoomSeed;

    private bool _cleanEligible;
    private bool _spentFrost;
    private bool _emergencyUsed;
    private float _emergencyArmed;
    private int _wagerStage;

    private float _age;
    public float Clock;
    private float _freezeTime;
    private float _frostTime;
    private bool _cleared;
    private MinigameResult _pendingResult;
    private readonly bool[] _strikes = new bool[2];
    private ReceiptNext _receiptNext;

    private float _echoWait;
    private bool _echoArmed;
    private float _swordHold;

    // 상점과 이벤트의 투표
    private readonly int[] _cursor = new int[2];
    private readonly bool[] _locked = new bool[2];
    private float _voteDelay;
    private float _voteTime;
    private readonly List<ArcadeItem> _shopRows = new List<ArcadeItem>();
    private readonly HashSet<int> _sold = new HashSet<int>();
    private readonly List<Branch> _branches = new List<Branch>();
    private string _eventName;

    private readonly float[] _lastX = new float[2];
    private readonly float[] _lastY = new float[2];
    private int _countdownShown;
    private string _lastVoteLog;

    public bool IsBoss => Stage == BossStage;
    public bool IsActive => Phase != ArcadePhase.Idle;

    // ---- 원정 ----

    public void Start(Random random)
    {
        _random = random;
        Stage = 1;
        Hp = MaxHp;
        Cleared = 0;
        Coins = 4;
        Score = 0;
        Combo = 0;
        Mult = 1f;
        Fails = 0;
        Relics.Clear();
        Boosters.Clear();
        Boosters.Add(ArcadeCatalog.Lens);
        Feed.ClearBoard();
        ChapterRoute();
        _visits[0] = "shop";
        _visits[1] = "event";
        if (_random.NextDouble() < 0.5)
        {
            _visits[0] = "event";
            _visits[1] = "shop";
        }

        _emergencyUsed = false;
        _emergencyArmed = 0f;
        _wagerStage = 0;
        Begin();
        Phase = ArcadePhase.Idle;
    }

    public void Stop()
    {
        Phase = ArcadePhase.Idle;
        _flow = null;
    }

    private void ChapterRoute()
    {
        List<ArcadeGame> rooms = Shuffle(ArcadeCatalog.Games);
        HashSet<string> used = new HashSet<string>();
        int count = 0;
        for (int i = 0; i < rooms.Count && count < StageCount; i++)
        {
            if (used.Contains(rooms[i].Layout)) continue;
            Route[count++] = rooms[i];
            used.Add(rooms[i].Layout);
        }

        // 배치가 모자라면 남은 관문으로 채운다.
        for (int i = 0; i < rooms.Count && count < StageCount; i++)
        {
            if (Array.IndexOf(Route, rooms[i]) < 0) Route[count++] = rooms[i];
        }
    }

    private List<T> Shuffle<T>(IList<T> items)
    {
        List<T> list = new List<T>(items);
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = _random.Next(i + 1);
            T swap = list[i];
            list[i] = list[j];
            list[j] = swap;
        }

        return list;
    }

    // 다음 관문(또는 최종전)을 준비한다. 재도전은 같은 시드를 쓴다.
    private void Begin()
    {
        _cleanEligible = true;
        _spentFrost = false;
        RoomSeed = _random.Next(int.MaxValue);
    }

    public ArcadeGame Current => IsBoss ? null : Route[Math.Max(0, Math.Min(StageCount - 1, Stage - 1))];

    public string RoomName => IsBoss ? "마녀의 역류" : Current.Name;

    public IMinigameRule CreateRule()
    {
        return CreateRule(RoomSeed);
    }

    private IMinigameRule CreateRule(int seed)
    {
        if (!IsBoss) return Current.Create(seed);

        string[] route = new string[StageCount];
        for (int i = 0; i < StageCount; i++) route[i] = Route[i].Id;
        return new ArcadeBossRule(route, seed, HasRelic("ward"));
    }

    private bool HasRelic(string id)
    {
        return Relics.Exists(item => item.Id == id);
    }

    private int CountBooster(string id)
    {
        int count = 0;
        for (int i = 0; i < Boosters.Count; i++)
        {
            if (Boosters[i].Id == id) count++;
        }

        return count;
    }

    private void Acquire(ArcadeItem item)
    {
        if (item.Consumable)
        {
            Boosters.Add(item);
            return;
        }

        if (HasRelic(item.Id)) return;

        Relics.Add(item);
        if (item.Id == "wick") Boosters.Add(ArcadeCatalog.Frost);
    }

    private bool Consume(string id)
    {
        int index = Boosters.FindIndex(item => item.Id == id);
        if (index < 0) return false;

        Boosters.RemoveAt(index);
        if (!IsBoss) _cleanEligible = false;
        return true;
    }

    // ---- 관문 ----

    // 컷씬이 열려 관문이 보이기 시작했다.
    public void BeginRoom(GameFlowSystem flow)
    {
        _flow = flow;
        Clock = flow.Run.GetRule(0)?.Duration ?? 0f;
        _freezeTime = 0f;
        _frostTime = 0f;
        _echoWait = 0f;
        _echoArmed = false;
        _swordHold = 0f;
        Enter(ArcadePhase.Intro);
        if (IsBoss) Play(SoundId.Boss);

        string tag = IsBoss ? "최종전" : "관문 " + Stage.ToString("00");
        if (IsBoss) Feed.ShowIntro(tag + " · 42초", RoomName, "마녀탄을 지나온 관문 장치로 강화하고, 금빛 박자에 함께 반격하세요. (" + RouteText() + ")", "1P   장치 조작  ·  금빛 박자에 SPACE", "2P   장치 조작  ·  금빛 박자에 ENTER", IntroTime);
        else Feed.ShowIntro(tag + " · " + Clock.ToString("0") + "초", RoomName, Current.Verb, "1P   " + Current.Sword, "2P   " + Current.Wand, IntroTime);
        Log(tag + ": " + RoomName + " · " + Status, false);
        if (IsBoss)
        {
            Log("마녀탄을 장치로 강화하고 금빛 박자에 1P SPACE, 2P ENTER로 반격! (" + RouteText() + ")", false);
        }
        else
        {
            ArcadeGame game = Current;
            Log(game.Verb + " · 1P " + game.Sword + " · 2P " + game.Wand, false);
        }

        if (!IsBoss && CountBooster("ticket") > 0) Log("거울 극장 입장권: W 또는 ↑로 직접 연습");
    }

    private string RouteText()
    {
        return Route[0].Name + " → " + Route[1].Name + " → " + Route[2].Name;
    }

    public string Status
    {
        get
        {
            string items = "";
            int lens = CountBooster("lens");
            int frost = CountBooster("frost");
            if (lens > 0) items += " · 돋보기[1] ×" + lens;
            if (frost > 0) items += " · 모래시계[2] ×" + frost;
            return "체력 " + Hp + "/" + MaxHp + " · 금화 " + Coins + "G · 점수 " + Score + items;
        }
    }

    public string PlayStatus => "남은 " + Math.Max(0f, Clock).ToString("0.0") + "초 · " + Status;

    private void Enter(ArcadePhase phase)
    {
        Phase = phase;
        _age = 0f;
        _countdownShown = -1;
        // 진행 기록은 관문 밖(보상, 상점, 이벤트, 결과)에서만 보인다.
        Feed.BoardVisible = phase != ArcadePhase.Intro && phase != ArcadePhase.Countdown && phase != ArcadePhase.Play && phase != ArcadePhase.Practice && phase != ArcadePhase.Idle;
        if (_flow != null) _flow.Run.ActiveSlot = phase == ArcadePhase.Play || phase == ArcadePhase.Practice ? 0 : -1;
    }

    private static void Play(string sound)
    {
        Main.Instance.Audio.Play(sound);
    }

    private static UIFeed Feed => Main.Instance.UI.Feed;

    // 로그와 함께 화면 오른쪽 진행 기록에도 남긴다.
    private void Log(string message, bool board = true)
    {
        _flow?.Stages.Log("[아케이드] " + message);
        if (board) Feed.Post(message);
    }

    // 개발용. 진행 중인 관문의 결과를 강제로 낸다.
    public void Force(MinigameResult result)
    {
        if (Phase != ArcadePhase.Play && Phase != ArcadePhase.Practice) return;

        IMinigameRule rule = _flow?.Run.GetRule(0);
        if (rule is ArcadeRule arcade) arcade.Force(result);
        else if (rule is ArcadeBossRule boss) boss.Force(result);
    }

    private static bool Settled(IMinigameRule rule)
    {
        if (rule is ArcadeRule arcade) return arcade.Settled;
        if (rule is ArcadeBossRule boss) return boss.Settled;
        return false;
    }

    private static string RuleHint(IMinigameRule rule)
    {
        return rule != null ? rule.Hint : "";
    }

    // ---- 프레임 ----

    public void Tick(float deltaTime, PlayerInput p1, PlayerInput p2, GameFlowSystem flow)
    {
        _flow = flow;
        float dt = Math.Max(0f, Math.Min(0.1f, deltaTime));
        _age += dt;
        bool action = p1.Action || p2.Action;
        bool upEdge = Edge(p1.Y, _lastY[0]) > 0 || Edge(p2.Y, _lastY[1]) > 0;

        switch (Phase)
        {
            case ArcadePhase.Intro:
                if (!IsBoss && upEdge && _age > 0.12f && Consume("ticket")) StartPractice();
                else if (_age >= IntroTime || _age > 0.25f && action)
                {
                    Feed.HideIntro();
                    Enter(ArcadePhase.Countdown);
                }
                break;

            case ArcadePhase.Countdown:
                int count = 3 - (int)Math.Floor(_age);
                if (_age >= CountdownTime)
                {
                    Play(SoundId.Go);
                    Feed.ShowBanner("시작!", BannerTone.Normal, 0.8f);
                    Log("시작!", false);
                    Enter(ArcadePhase.Play);
                }
                else if (count != _countdownShown)
                {
                    _countdownShown = count;
                    Play(SoundId.Count);
                    Feed.ShowBanner(count.ToString(), BannerTone.Normal, 0.9f);
                    Log(count.ToString(), false);
                }
                break;

            case ArcadePhase.Practice:
            case ArcadePhase.Play:
                Play(dt, p1, p2);
                break;

            case ArcadePhase.Reaction:
                if (_age >= ReactionTime)
                {
                    Enter(ArcadePhase.Closing);
                    flow.Enqueue(new MinigameFinishedEvent { Result = _pendingResult });
                }
                break;

            case ArcadePhase.Payout:
                if (_age > 1.95f || _age > 0.4f && action) AfterGold();
                break;

            case ArcadePhase.Shop:
                ShopInput(dt, p1, p2);
                break;

            case ArcadePhase.Event:
                EventInput(dt, p1, p2);
                break;

            case ArcadePhase.Receipt:
                if (_age > 0.24f && action)
                {
                    if (_receiptNext == ReceiptNext.Retry) RequestRoom();
                    else NextRoom();
                }
                break;

            case ArcadePhase.Finisher:
                PlayerInput[] inputs = { p1, p2 };
                for (int i = 0; i < 2; i++)
                {
                    if (_age <= 0.16f || !inputs[i].Action || _strikes[i]) continue;
                    _strikes[i] = true;
                    Play(i == 0 ? SoundId.Hit : SoundId.Spell);
                    Log((i + 1) + "P 일격!");
                }

                if (_strikes[0] && _strikes[1])
                {
                    Enter(ArcadePhase.FinalBlow);
                    Play(SoundId.Boss);
                    Log("함께, 마지막 일격!");
                }
                break;

            case ArcadePhase.FinalBlow:
                if (_age > 1.05f) Finish(true);
                break;

            case ArcadePhase.Victory:
            case ArcadePhase.Defeat:
                if (_age > 0.35f && action)
                {
                    Enter(ArcadePhase.Idle);
                    flow.Enqueue(new RunStartRequestedEvent());
                }
                break;
        }

        _lastX[0] = p1.X;
        _lastX[1] = p2.X;
        _lastY[0] = p1.Y;
        _lastY[1] = p2.Y;
    }

    private static int Edge(float value, float last)
    {
        if (value > 0.5f && last <= 0.5f) return 1;
        if (value < -0.5f && last >= -0.5f) return -1;
        return 0;
    }

    private void StartPractice()
    {
        _flow.Run.ReplaceRule(0, CreateRule(RoomSeed ^ 0x5bd1e995));
        Clock = _flow.Run.GetRule(0).Duration;
        Feed.HideIntro();
        Enter(ArcadePhase.Practice);
        Log("연습 시작! 체력은 줄지 않아요.");
    }

    private void EndPractice()
    {
        _flow.Run.ReplaceRule(0, CreateRule());
        Clock = _flow.Run.GetRule(0).Duration;
        _echoWait = 0f;
        _echoArmed = false;
        _swordHold = 0f;
        Log("연습 종료");
        Enter(ArcadePhase.Countdown);
    }

    private bool OffersEmergencyFrost => IsBoss && !_emergencyUsed && CountBooster("frost") == 0;

    private void UseItem(string id, IMinigameRule rule)
    {
        if (Phase != ArcadePhase.Play || _freezeTime > 0f || _frostTime > 0f || Settled(rule)) return;

        if (id == "frost" && OffersEmergencyFrost)
        {
            if (Coins < 7) return;
            if (_emergencyArmed <= 0f)
            {
                _emergencyArmed = 2f;
                Log("모래시계가 없어요. 2초 안에 한 번 더 누르면 7G로 발동 (원정당 한 번)");
                return;
            }

            _emergencyArmed = 0f;
            _emergencyUsed = true;
            Coins -= 7;
        }
        else if (!Consume(id))
        {
            return;
        }

        _emergencyArmed = 0f;
        if (id == "lens")
        {
            _freezeTime = 3f;
            Log("도깨비 돋보기 · 시간 정지 3초: " + RuleHint(rule));
        }
        else
        {
            if (!IsBoss) _spentFrost = true;
            _frostTime = 4f;
            Log("모래시계 발동! 4초간 느려져요.");
        }
    }

    // 잔향 손잡이: SPACE를 짧게 눌렀다 떼면 0.24초 뒤 한 번 더 누른 것으로 친다.
    private PlayerInput SwordEcho(float dt, PlayerInput p)
    {
        if (!HasRelic("echo")) return p;

        if (p.Action)
        {
            _echoWait = 0f;
            _echoArmed = true;
            _swordHold = 0f;
        }

        if (_echoArmed)
        {
            if (p.Held)
            {
                _swordHold += dt;
            }
            else
            {
                if (_swordHold < 0.23f) _echoWait = 0.24f;
                _echoArmed = false;
            }
        }

        if (_echoWait > 0f)
        {
            _echoWait -= dt;
            if (_echoWait <= 0f && !p.Held)
            {
                p.Action = true;
                Log("잔향 베기");
            }
        }

        return p;
    }

    private void Play(float dt, PlayerInput p1, PlayerInput p2)
    {
        bool practicing = Phase == ArcadePhase.Practice;
        IMinigameRule rule = _flow.Run.GetRule(0);
        if (rule == null) return;

        if (!practicing)
        {
            if (_emergencyArmed > 0f) _emergencyArmed = Math.Max(0f, _emergencyArmed - dt);
            if (p1.Item1 || p2.Item1) UseItem("lens", rule);
            else if (p1.Item2 || p2.Item2) UseItem("frost", rule);

            if (_freezeTime > 0f)
            {
                _freezeTime -= dt;
                if (_freezeTime <= 0f) Log("돋보기 끝. 다시 움직여요.");
                return;
            }

            if (_frostTime > 0f)
            {
                _frostTime -= dt;
                dt *= 0.40f;
                if (_frostTime <= 0f) Log("모래시계 끝");
            }
        }

        p1 = SwordEcho(dt, p1);
        if (p1.Action) Play(SoundId.Hit);
        if (p2.Action) Play(SoundId.Spell);
        bool settled = Settled(rule);
        float step = settled ? dt : Math.Min(dt, Clock);
        if (!settled) Clock = Math.Max(0f, Clock - step);
        MinigameResult outcome = rule.Tick(step, p1, p2);
        bool expired = Clock <= 0f && !Settled(rule);

        if (rule is ArcadeBossRule boss && boss.WardSpent && HasRelic("ward"))
        {
            Relics.RemoveAll(item => item.Id == "ward");
            Log("부엉이가 탄을 되찾았어!");
        }

        if (practicing)
        {
            if (outcome != MinigameResult.None || expired) EndPractice();
            return;
        }

        if (outcome == MinigameResult.Success)
        {
            Close(true);
            return;
        }

        if (outcome != MinigameResult.Failure && !expired) return;

        // 기억 태엽: 일반 관문은 한 번 처음부터 다시 한다.
        if (!IsBoss && Consume("spool"))
        {
            bool lost = _wagerStage == Stage;
            _wagerStage = 0;
            _spentFrost = false;
            _flow.Run.ReplaceRule(0, CreateRule());
            Clock = _flow.Run.GetRule(0).Duration;
            _echoWait = 0f;
            _echoArmed = false;
            Log(lost ? "시간을 되감았어요. 판돈은 잃었어요." : "시간을 되감았어요!");
            return;
        }

        Close(false);
    }

    private void Close(bool win)
    {
        _cleared = win;
        _pendingResult = win ? MinigameResult.Success : MinigameResult.Failure;
        _emergencyArmed = 0f;
        Play(win ? SoundId.Win : SoundId.Lose);
        Feed.ShowBanner(win ? (IsBoss ? "마녀의 결계 돌파!" : "돌파!") : "관문 실패", win ? BannerTone.Good : BannerTone.Bad, 1.8f);
        Log(win ? (IsBoss ? "마녀의 결계 돌파!" : "돌파!") : "관문 실패");
        Enter(ArcadePhase.Reaction);
    }

    // FlowEventHandler가 MinigameFinishedEvent를 받으면 부른다. 이벤트를 발행하지 않는다.
    public void CloseResult(MinigameResult result)
    {
        if (Phase != ArcadePhase.Closing) return;

        bool cleared = result == MinigameResult.Success;
        bool lostWager = !cleared && _wagerStage == Stage;
        if (!cleared)
        {
            _cleanEligible = false;
            _spentFrost = false;
            _wagerStage = 0;
            Hp--;
            Fails++;
            Combo = 0;
            Mult = 1f;
            if (Hp <= 0)
            {
                Finish(false);
                return;
            }

            Receipt("관문 실패 · 다시 도전!", "공용 체력 −1 · 연속 배율 ×1" + (lostWager ? " · 판돈을 잃었어요." : ""), ReceiptNext.Retry, "재도전");
            return;
        }

        if (IsBoss)
        {
            _strikes[0] = _strikes[1] = false;
            Enter(ArcadePhase.Finisher);
            Log("함께, 마지막 일격! 1P SPACE · 2P ENTER");
            return;
        }

        StampScore(false, out int chips, out int points, out int gold, out string extras);
        Cleared++;
        Enter(ArcadePhase.Payout);
        Play(SoundId.Coin);
        Log(Combo + "연속 돌파 · 관문 " + Stage.ToString("00") + " 돌파! " + chips + " × " + Mult.ToString("0.0") + " = " + points + " · +" + gold + " 금화" + extras);
    }

    private void StampScore(bool crown, out int chips, out int points, out int gold, out string extras)
    {
        Combo++;
        Mult = Math.Min(4f, 1f + (Combo - 1) * 0.5f);
        int seconds = (int)Math.Ceiling(Math.Max(0f, Clock));
        chips = (crown ? 240 : 100) + seconds * (crown ? 2 : 3);
        points = (int)Math.Round(chips * Mult);
        int baseGold = (crown ? 10 : 4) + Math.Min(4, (int)Math.Floor(Math.Max(0f, Clock) / 4f)) + Math.Min(Combo - 1, 3);
        bool clean = !crown && _cleanEligible;
        bool wager = !crown && _wagerStage == Stage;
        bool refill = !crown && _spentFrost && HasRelic("wick");
        gold = baseGold + (clean ? 2 : 0) + (wager ? 6 : 0);
        extras = "";
        if (clean) extras += " · 도구 없이 첫 돌파 +2G";
        if (wager)
        {
            _wagerStage = 0;
            Acquire(ArcadeCatalog.Frost);
            extras += " · 내기 성공 +6G · 모래시계 +1";
        }

        if (refill)
        {
            Acquire(ArcadeCatalog.Frost);
            extras += " · 심지로 모래시계 +1";
        }

        Score += points;
        Coins += gold;
    }

    private void Receipt(string title, string body, ReceiptNext next, string prompt)
    {
        _receiptNext = next;
        Enter(ArcadePhase.Receipt);
        Log(title + " · " + body + " (SPACE 또는 ENTER " + prompt + ")");
    }

    private void RequestRoom()
    {
        Play(SoundId.Door);
        Enter(ArcadePhase.Idle);
        _flow.Enqueue(new ArcadeRoomRequestedEvent());
    }

    private void NextRoom()
    {
        Stage++;
        Begin();
        RequestRoom();
    }

    private void AfterGold()
    {
        if (Stage == StageCount)
        {
            NextRoom();
            return;
        }

        if (_visits[Stage - 1] == "shop") OpenShop();
        else OpenEvent();
    }

    private void Finish(bool win)
    {
        if (win)
        {
            StampScore(true, out _, out _, out _, out _);
            Cleared = 4;
        }

        int previous = _best;
        _best = Math.Max(_best, Score);
        Enter(win ? ArcadePhase.Victory : ArcadePhase.Defeat);
        Feed.ShowBanner(win ? "지옥성 함락!" : "원정 종료", win ? BannerTone.Good : BannerTone.Bad, 3f);

        string path = "";
        for (int i = 0; i < Math.Min(Stage, StageCount); i++) path += (i > 0 ? " › " : "") + Route[i].Name;
        if (IsBoss) path += " › 마녀의 달빛 왕좌";
        Log((win ? "지옥성 함락!" : "원정 종료") + " · " + path + " · 돌파 " + Cleared + "/4 · 점수 " + Score + " · " + (_best > previous ? "최고 기록 갱신 " : "최고 점수 ") + _best + " (행동 키로 새 원정)");
    }

    // ---- 상점과 이벤트 ----

    private static int Direction(int edgeX, int edgeY)
    {
        if (edgeX != 0) return edgeX;
        // 아래(-Y 입력)가 다음
        return -edgeY;
    }

    private void OpenShop()
    {
        List<ArcadeItem> stock = new List<ArcadeItem>();
        ArcadeItem[] candidates = { ArcadeCatalog.Lens, ArcadeCatalog.Ticket, ArcadeCatalog.Spool, ArcadeCatalog.Echo, ArcadeCatalog.Ward };
        for (int i = 0; i < candidates.Length; i++)
        {
            if (!HasRelic(candidates[i].Id)) stock.Add(candidates[i]);
        }

        stock = Shuffle(stock);
        List<ArcadeItem> rows = new List<ArcadeItem> { ArcadeCatalog.Frost, ArcadeCatalog.Wick };
        if (stock.Count > 0) rows.Add(stock[0]);
        _shopRows.Clear();
        _shopRows.AddRange(Shuffle(rows));
        _sold.Clear();
        ResetVote(0);
        Enter(ArcadePhase.Shop);

        string list = "";
        for (int i = 0; i < _shopRows.Count; i++) list += (i + 1) + ") " + _shopRows[i].Name + " " + _shopRows[i].Price + "G  ";
        Log("뿔난 상인의 가게 · " + Coins + "G · " + list + (_shopRows.Count + 1) + ") 다음 관문으로");
        Log("둘이 같은 물건을 고르면 공동 금화로 사요. 1P A·D, 2P ←→ 이동, 행동 키 확정");
        LogVote(ShopLabel);
    }

    private string ShopClosed(int index)
    {
        if (_sold.Contains(index)) return "매진";
        if (index < _shopRows.Count && _shopRows[index].Price > Coins) return "금화 부족";
        return "";
    }

    private string ShopLabel(int index)
    {
        return index < _shopRows.Count ? _shopRows[index].Name : "다음 관문";
    }

    private void ShopInput(float dt, PlayerInput p1, PlayerInput p2)
    {
        if (_voteDelay > 0f)
        {
            _voteDelay -= dt;
            if (_voteDelay > 0f) return;

            int index = _cursor[0];
            if (index == _shopRows.Count)
            {
                NextRoom();
                return;
            }

            ArcadeItem item = _shopRows[index];
            Coins -= item.Price;
            _sold.Add(index);
            Acquire(item);
            Play(SoundId.Coin);
            _locked[0] = _locked[1] = false;
            _voteDelay = 0f;
            Log(item.Name + " 획득 · −" + item.Price + " 금화" + (item.Id == "wick" ? " · 모래시계 +1" : "") + " · 남은 " + Coins + "G");

            int next = -1;
            for (int i = 0; i < _shopRows.Count; i++)
            {
                if (ShopClosed(i) != "") continue;
                next = i;
                break;
            }

            _cursor[0] = _cursor[1] = next < 0 ? _shopRows.Count : next;
            LogVote(ShopLabel);
            return;
        }

        int count = _shopRows.Count + 1;
        PlayerInput[] inputs = { p1, p2 };
        for (int i = 0; i < 2; i++)
        {
            int d = Direction(Edge(inputs[i].X, _lastX[i]), Edge(inputs[i].Y, _lastY[i]));
            if (d != 0 && !_locked[i])
            {
                _cursor[i] = (_cursor[i] + d + count) % count;
                Play(SoundId.Flip);
            }

            if (!inputs[i].Action) continue;

            string reason = ShopClosed(_cursor[i]);
            if (reason != "") Log(reason);
            else _locked[i] = !_locked[i];
            Play(SoundId.Confirm);
        }

        if (_locked[0] && _locked[1])
        {
            if (_cursor[0] == _cursor[1])
            {
                _voteDelay = 0.25f;
            }
            else
            {
                _locked[0] = _locked[1] = false;
                Log("같은 물건을 골라야 살 수 있어요.");
            }
        }

        LogVote(ShopLabel);
    }

    private void ResetVote(float time)
    {
        _cursor[0] = _cursor[1] = 0;
        _locked[0] = _locked[1] = false;
        _voteDelay = 0f;
        _voteTime = time;
        _lastVoteLog = null;
    }

    private void LogVote(Func<int, string> label)
    {
        string text = "1P " + label(_cursor[0]) + (_locked[0] ? " ✓" : "") + " · 2P " + label(_cursor[1]) + (_locked[1] ? " ✓" : "");
        if (text == _lastVoteLog) return;

        _lastVoteLog = text;
        Log(text);
    }

    // 다음 관문과 배치가 겹치지 않는 다른 관문 두 개(없으면 null)
    private void AlternateRooms(out ArcadeGame alternate, out ArcadeGame other)
    {
        List<ArcadeGame> choices = Shuffle(ArcadeCatalog.Games);
        List<ArcadeGame> result = new List<ArcadeGame>();
        for (int i = 0; i < choices.Count; i++)
        {
            ArcadeGame game = choices[i];
            if (Array.IndexOf(Route, game) >= 0) continue;

            bool clash = false;
            for (int j = 0; j < StageCount; j++)
            {
                if (j != Stage && Route[j].Layout == game.Layout) clash = true;
            }

            if (!clash) result.Add(game);
        }

        alternate = result.Count > 0 ? result[0] : null;
        other = result.Count > 1 ? result[1] : null;
    }

    private void OpenEvent()
    {
        bool owl = _random.NextDouble() < 0.5;
        AlternateRooms(out ArcadeGame alternate, out ArcadeGame other);
        ArcadeGame next = Route[Stage];
        _branches.Clear();

        if (owl)
        {
            _eventName = "눈먼 별점술사";
            Log("별의 샛길 · 눈먼 별점술사: “다음은 " + next.Name + "이야. 길을 바꿔 줄까, " + (HasRelic("ward") ? "태엽을 줄까?”" : "부엉이를 빌려줄까?”"));
            _branches.Add(new Branch
            {
                Name = "길 바꾸기",
                Detail = (alternate != null ? alternate.Name + " 열기 · " : "") + "돋보기 +1",
                Result = () =>
                {
                    if (alternate != null) Route[Stage] = alternate;
                    Acquire(ArcadeCatalog.Lens);
                    return "새 길이 열렸어요 · " + Route[Stage].Name + " · 돋보기 +1";
                }
            });

            if (HasRelic("ward"))
            {
                _branches.Add(new Branch
                {
                    Name = "기억 태엽 받기",
                    Detail = "일반 관문에서 실패하면 한 번 다시 하기",
                    Result = () =>
                    {
                        Acquire(ArcadeCatalog.Spool);
                        return "기억 태엽 획득";
                    }
                });
            }
            else
            {
                _branches.Add(new Branch
                {
                    Name = "부엉이 부르기",
                    Detail = "보스전에서 놓친 마녀탄을 한 번 되찾기",
                    Result = () =>
                    {
                        Acquire(ArcadeCatalog.Ward);
                        return "부엉이 깃털 획득 · 보스전에서 놓친 탄을 한 번 되찾아요.";
                    }
                });
            }
        }
        else
        {
            _eventName = "해골 도박사의 내기";
            Log("주사위 골목 · 해골 도박사의 내기: “거울은 공짜야. 주사위는 세 닢 걸고 굴려.”");
            _branches.Add(new Branch
            {
                Name = "거울 극장 입장권 받기",
                Detail = "다음 관문을 체력 소모 없이 연습",
                Result = () =>
                {
                    Acquire(ArcadeCatalog.Ticket);
                    return "입장권 획득 · 관문 소개 때 W 또는 ↑를 눌러 연습해요.";
                }
            });
            _branches.Add(new Branch
            {
                Name = "샛문에 3G 걸기",
                Cost = 3,
                Detail = "한 번에 돌파하면 6G와 모래시계. 실패하거나 되감으면 판돈을 잃어요.",
                Result = () =>
                {
                    ArcadeGame target = _random.NextDouble() < 0.5 ? alternate : other;
                    if (target != null) Route[Stage] = target;
                    Coins -= 3;
                    _wagerStage = Stage + 1;
                    return "판돈 3G · " + Route[Stage].Name + " · 첫 시도에 깨면 6G와 모래시계를 받아요.";
                }
            });
        }

        ResetVote(16f);
        Enter(ArcadePhase.Event);
        Log("1) " + _branches[0].Name + " — " + _branches[0].Detail + "  2) " + _branches[1].Name + " — " + _branches[1].Detail);
        Log("16초 안에 선택. 1P A·D, 2P ←→ 이동, 행동 키 확정. 한 명만 고르면 그대로, 다르게 고르면 추첨");
        LogVote(i => _branches[i].Name);
    }

    private void EventInput(float dt, PlayerInput p1, PlayerInput p2)
    {
        if (_voteDelay > 0f)
        {
            _voteDelay -= dt;
            if (_voteDelay > 0f) return;

            int a = _cursor[0];
            int b = _cursor[1];
            int pick = a == b ? a : _random.NextDouble() < 0.5 ? a : b;
            Branch branch = _branches[pick];
            string result = branch.Result();
            Receipt((a == b ? "함께 결정" : "의견 불일치 · 추첨") + " / " + branch.Name, result, ReceiptNext.NextRoom, "다음 관문");
            return;
        }

        PlayerInput[] inputs = { p1, p2 };
        for (int i = 0; i < 2; i++)
        {
            int d = Direction(Edge(inputs[i].X, _lastX[i]), Edge(inputs[i].Y, _lastY[i]));
            int target = d > 0 ? 1 : 0;
            if (d != 0 && !_locked[i] && target != _cursor[i])
            {
                _cursor[i] = target;
                Play(SoundId.Flip);
            }

            if (!inputs[i].Action) continue;

            Branch branch = _branches[_cursor[i]];
            if (branch.Cost > Coins) Log("금화가 부족해요.");
            else _locked[i] = !_locked[i];
            Play(SoundId.Confirm);
        }

        if (_locked[0] && _locked[1])
        {
            _voteDelay = 0.31f;
            return;
        }

        _voteTime = Math.Max(0f, _voteTime - dt);
        if (_voteTime <= 0f)
        {
            int who = _locked[0] ? 0 : _locked[1] ? 1 : -1;
            if (who < 0)
            {
                Receipt("선택 안 함 · 원래 길로", "다음 관문: " + Route[Stage].Name, ReceiptNext.NextRoom, "다음 관문");
                return;
            }

            Branch branch = _branches[_cursor[who]];
            string result = branch.Result();
            Receipt((who + 1) + "P의 결정 / " + branch.Name, result, ReceiptNext.NextRoom, "다음 관문");
            return;
        }

        LogVote(i => _branches[i].Name);
    }
}
