using System;
using System.Collections.Generic;
using CoopHell;

// 캠페인(스토리 원정). 기획 패키지의 CoopHell.Expedition(웹 HellDemoCampaign·HellBodyParts를 옮긴 순수 C#)을 진행한다(2026-12-12 기획 패키지 채택).
// 진행(회차는 시드에서 정해지는 5종 중 하나):
//  광차 → 대장간(변이가 있으면 분기 관문) → 지하 감옥(변이가 있으면 분기 관문) → 마녀의 회전 결계
// - 관문 시작: 소개 카드(목표, 좌석별 할 일) → SPACE 또는 ENTER 한 번 → 3·2·1 → 시작
//   (패키지의 ReadyGate「함께 꾹」 대신. 2026-12-12 개발 담당 지시)
// - 관문 성공: 각자 없는 신체 부위 하나를 고른다(A·D/←·→, SPACE/ENTER로 확정) → 결합 → 다음 관문
// - 관문 실패: 회차의 변이 순서대로 한 사람이 변이(나무통·밧줄·랜턴·양동이·방패·풀무·자석·큰북·우산·팬) → 다음 관문
// - 결계: 구역을 봉인할 때마다 부위 보상(이미 다 모은 사람 몫은 +5초). 지면 결계 입장 때 몸으로 재도전
// - 결계 승리: 부위 10/10이면 진 엔딩, 아니면 일반 엔딩 → 새 원정(새 시드)
// 판정은 웹처럼 0.05초 이하 조각으로 나눠 진행하고, 새로 누른 입력은 첫 조각에만 넣는다(UNITY_PORT_CHECKLIST 「렌더 한 번 ≠ 규칙 한 틱」).
// GameFlowSystem이 소유하고 Tick에서 구동한다. 방 화면 규칙(CartRule 등)은 RunFlow 칸에 두고 이 클래스가 만든다.
public sealed class StoryFlow
{
    public enum Step
    {
        Idle,
        // 소개 카드(SPACE 또는 ENTER 한 번)
        Gate,
        // 3·2·1
        Opening,
        Play,
        // 부위 고르기(관문 성공, 결계 봉인)
        Reward,
        // 관문 결과(다음 관문으로)
        Result,
        // 결계 실패(재도전)
        Retry,
        // 엔딩으로 넘어가는 중
        Ended
    }

    public static Rules Rules;

    private const double SliceTime = 0.05;
    private const double MaxFrame = 0.25;
    private const float OpeningTime = 1.2f;
    private const float ResultLock = 0.6f;

    public Step Phase = Step.Idle;
    public Expedition Journey;
    public uint Seed;

    private float _gateAge;
    // 컷씬을 넘긴 키가 소개 카드까지 바로 넘기지 않도록 잠깐 입력을 막는다.
    private const float GateLock = 0.3f;
    private float _openingLeft;
    private int _openingShown;
    private float _resultAge;
    private bool _wantNext;
    private readonly int[] _cursor = new int[2];
    private readonly bool[] _locked = new bool[2];
    private readonly int[] _direction = new int[2];
    private readonly List<string> _sounds = new List<string>();
    private readonly bool[] _heldBefore = new bool[2];
    private int _bossStage = -1;
    private int _turnFrom = -1;
    private int _turnTo = -1;
    private int _fixSeat = -1;
    private string _lastHint;
    private readonly string[] _shownForms = new string[2];
    private readonly Random _random = new Random();

    public bool IsBoss => Journey != null && Journey.Boss != null;
    public BossRoom Boss => Journey?.Boss;

    // 결계: 입력을 받는 칸(지금 구역)
    public int ActiveSector => IsBoss ? Boss.Stage : 0;

    // ---- 시작 ----

    // 새 원정. 시드는 부호 없는 32비트(웹 cycleForSeed와 같은 연산으로 회차가 정해진다)
    public void Begin()
    {
        Seed = (uint)_random.Next() ^ ((uint)_random.Next() << 16);
        Journey = new Expedition(Rules, Seed);
        Journey.Sound += OnSound;
        Phase = Step.Idle;
        _bossStage = -1;
        SyncForms(true);
    }

    public void Stop()
    {
        if (Journey != null) Journey.Sound -= OnSound;
        Journey = null;
        _gateAge = 0f;
        Phase = Step.Idle;
        _sounds.Clear();
    }

    public string CycleLabel => Journey?.Story != null ? Rules.cycles[Journey.Story.Body.Cycle].label : "";

    private void OnSound(string name)
    {
        _sounds.Add(name);
    }

    // ---- 방 만들기(TransitionCovered 처리 중에 부른다. 이벤트를 내지 않는다) ----

    // 맵 번호: 0 광산, 1 대장간, 2 지하 감옥, ArcadeFlow.StageRoom(분기판)
    public void Build(GameFlowSystem flow)
    {
        RunFlow run = flow.Run;
        run.StageIndex = Journey.Gate;
        _bossStage = -1;
        _fixSeat = -1;
        if (IsBoss)
        {
            BossRoom boss = Boss;
            for (int i = 0; i < 3; i++)
            {
                BossRoom.Sector sector = boss.Sectors[i];
                int map = sector.Branch != null ? ArcadeFlow.StageRoom : i;
                StageInfo info = flow.Stages.Spawn(map, i);
                if (!info.IsValid) return;
                Main.Instance.Units.SpawnPlayers(i);
                run.AddSlot(ViewOf(sector.Cart, sector.Classic, sector.Branch, true), info);
            }

            return;
        }

        int room = Journey.Branch != null ? ArcadeFlow.StageRoom : Journey.Gate;
        StageInfo stage = flow.Stages.Spawn(room, 0);
        if (!stage.IsValid) return;
        Main.Instance.Units.SpawnPlayers(0);
        run.AddSlot(ViewOf(Journey.Cart, Journey.Classic, Journey.Branch, false), stage);
    }

    private static IMinigameRule ViewOf(CartRoom cart, ClassicRoom classic, Match branch, bool boss)
    {
        if (cart != null) return new CartRule(cart);
        if (branch != null) return new BoardRule(branch, boss);
        if (classic is ForgeRoom forge) return new ForgeRule(forge);
        return new PrisonRule((PrisonRoom)classic);
    }

    // 관문 이름(소개 카드, HUD)
    public string RoomTitle(RunFlow run)
    {
        if (Journey == null) return "";
        if (IsBoss) return "마녀의 회전 결계";
        if (Journey.Branch != null) return Journey.Branch.Board.title;
        return RunFlow.StageNames[Journey.Gate];
    }

    // 화면이 열리면 소개 카드부터. 기획 웹 빌드처럼 1P SPACE와 2P ENTER를 함께 꾹 눌러 자물쇠를 채워야 시작(2026-12-12 웹 우선, ReadyGate)
    // 첫 관문(광차)은 웹 소개 카드(HudView 웹 화면), 나머지 관문은 기존 소개 카드
    public void Open(GameFlowSystem flow)
    {
        flow.Run.ActiveSlot = 0;
        _gateAge = 0f;
        Phase = Step.Gate;
        if (Gate != null) Gate.Sound -= OnSound;
        Gate = new ReadyGate(Rules);
        Gate.Sound += OnSound;
        WebRoom = !IsBoss && flow.Run.GetRule(0) is CartRule;
        if (!WebRoom) ShowBrief(flow.Run, 600f);
        Main.Instance.Input.ClearGameplay();
    }

    // 지금 관문을 웹 화면(소개 카드, 계기판, 위·아래 틀)으로 그리는지. 첫 관문(광차)만
    public bool WebRoom { get; private set; }
    // 소개 카드 자물쇠(1P·2P 채움)
    public ReadyGate Gate { get; private set; }
    public bool AtGate => Phase == Step.Gate;
    // 3·2·1 숫자. 세는 중이 아니면 0
    public int Countdown => Phase == Step.Opening ? _openingShown : 0;

    private void ShowBrief(RunFlow run, float seconds)
    {
        IMinigameRule rule = run.GetRule(IsBoss ? ActiveSector : 0);
        if (rule == null) return;

        IRuleBrief brief = rule as IRuleBrief;
        string heading = IsBoss
            ? "마녀의 회전 결계 · 구역마다 " + Boss.Needed + "번 · " + Boss.Duration.ToString("0") + "초"
            : (Journey.Gate + 1) + "번째 관문 · " + CycleLabel + " · " + Journey.TimeLeft.ToString("0") + "초";
        heading += IsBoss ? "" : "\n1P SPACE + 2P ENTER 함께 꾹 눌러 시작";
        Main.Instance.UI.Feed.ShowIntro(heading, IsBoss ? "마녀의 회전 결계 · " + rule.Name : rule.Name, brief?.Verb, brief?.Sword, brief?.Wand, seconds, RunFlow.IconOf(rule));
    }

    // ---- 진행 ----

    public void Tick(float deltaTime, PlayerInput p1, PlayerInput p2, GameFlowSystem flow)
    {
        if (Journey == null) return;

        InputFrame a = Frame(p1, 0);
        InputFrame b = Frame(p2, 1);
        switch (Phase)
        {
            case Step.Gate:
                _gateAge += deltaTime;
                // 자물쇠가 채워지면(pinLock) 잠깐 뒤 열린다.
                if (_gateAge > GateLock && Gate.Tick(deltaTime, a, b))
                {
                    Main.Instance.UI.Feed.HideIntro();
                    Phase = Step.Opening;
                    _openingLeft = OpeningTime;
                    _openingShown = 0;
                    Main.Instance.Input.ClearGameplay();
                }

                break;
            case Step.Opening:
                TickOpening(deltaTime, flow);
                break;
            case Step.Play:
                TickPlay(deltaTime, a, b, flow);
                break;
            case Step.Reward:
                TickReward(a, b, flow);
                break;
            case Step.Result:
            case Step.Retry:
                _resultAge += deltaTime;
                if (_resultAge > ResultLock && (p1.Action || p2.Action)) _wantNext = true;
                if (_wantNext && Journey.Advance())
                {
                    _wantNext = false;
                    Main.Instance.UI.Feed.Clear();
                    Phase = Step.Idle;
                    SyncForms(true);
                    flow.Enqueue(new StoryRoomRequestedEvent());
                }

                break;
        }

        SyncViews(deltaTime, flow);
        PlaySounds();
    }

    private InputFrame Frame(PlayerInput input, int seat)
    {
        // 판정 좌표는 화면 아래가 +y라 위(W·↑)를 -1로 넣는다.
        return new InputFrame(input.X, -input.Y, input.Held, input.Action, input.Freeze);
    }

    private void TickOpening(float deltaTime, GameFlowSystem flow)
    {
        UIFeed feed = Main.Instance.UI.Feed;
        _openingLeft = Math.Max(0f, _openingLeft - deltaTime);
        int count = (int)Math.Ceiling(3f * _openingLeft / OpeningTime - 1e-4f);
        if (count > 0 && count != _openingShown)
        {
            _openingShown = count;
            // 웹 화면은 큰 글자 대신 위 가운데 숫자판(HudView)
            if (!WebRoom) feed.ShowBanner(count.ToString(), BannerTone.Normal, OpeningTime / 3f + 0.05f);
            Main.Instance.Audio.Play(SoundId.Count);
        }

        if (_openingLeft > 0f) return;

        if (!WebRoom) feed.ShowBanner(Journey.Gate == 0 && !IsBoss ? "탑승!" : "시작!", BannerTone.Normal, 0.58f);
        Main.Instance.Audio.Play(SoundId.Go);
        Main.Instance.Input.ClearGameplay();
        Journey.Release();
        Phase = Step.Play;
        if (IsBoss) Main.Instance.Audio.Play(SoundId.Boss);
    }

    private void TickPlay(float deltaTime, InputFrame a, InputFrame b, GameFlowSystem flow)
    {
        double dt = Math.Min(MaxFrame, deltaTime);
        // 광차 튜토리얼: 처음 만나는 위험물 앞에서 잠깐 시간을 늦춘다(기획 웹 cartGuide.advance).
        if (Journey.ActiveCart != null && flow.Run.GetRule(ActiveSector) is CartRule cart && cart.Room == Journey.ActiveCart) dt *= cart.Guide.Advance(cart.Room, (float)dt);
        int slices = Math.Max(1, (int)Math.Ceiling(dt / SliceTime));
        double step = dt / slices;
        JourneyPhase result = JourneyPhase.Play;
        for (int i = 0; i < slices; i++)
        {
            result = Journey.Tick(step, a, b);
            a.Pressed = b.Pressed = a.Freeze = b.Freeze = false;
            if (result != JourneyPhase.Play) break;
        }

        TrackBoss(flow);
        SyncForms(false);

        switch (result)
        {
            case JourneyPhase.Reward:
                BeginReward();
                break;
            case JourneyPhase.Continue:
                ShowResult(flow);
                break;
            case JourneyPhase.Retry:
                ShowRetry();
                break;
            case JourneyPhase.Normal:
            case JourneyPhase.Restored:
                Phase = Step.Ended;
                Main.Instance.Audio.Play(SoundId.Win);
                flow.Enqueue(new StoryEndedEvent { TrueEnding = result == JourneyPhase.Restored });
                break;
        }
    }

    // 결계: 구역 이동(카메라와 입력 칸), 형태 교정 주문
    private void TrackBoss(GameFlowSystem flow)
    {
        if (!IsBoss) return;

        BossRoom boss = Boss;
        if (boss.Phase == BattlePhase.Turn)
        {
            if (_turnTo != boss.Destination)
            {
                _turnFrom = boss.Stage;
                _turnTo = boss.Destination;
                Main.Instance.UI.Feed.Say("마녀", Rules.chatter.turn[Math.Min(1, Rules.chatter.turn.Length - 1)], 1.3f);
                Main.Instance.Audio.Play(boss.Rotation > 0 ? "turnRight" : "turnLeft");
            }
        }
        else _turnTo = -1;

        if (boss.Warning && _turnTo < 0 && boss.WarningTime > 1.7) Main.Instance.UI.Feed.Say("마녀", Rules.chatter.turn[0], 1.2f);

        if (boss.Stage != _bossStage)
        {
            bool first = _bossStage < 0;
            _bossStage = boss.Stage;
            flow.Run.ActiveSlot = boss.Stage;
            Main.Instance.Input.ClearGameplay();
            StageInfo stage = flow.Run.GetStage(boss.Stage);
            Main.Instance.Camera.ShowSingle(stage.View, stage.Origin, stage.Sky);
            if (!first) ShowBrief(flow.Run, 3f);
        }

        if (boss.FixSeat != _fixSeat)
        {
            _fixSeat = boss.FixSeat;
            if (_fixSeat >= 0)
            {
                string target = boss.FixTarget;
                Main.Instance.Audio.Play("witchCurse");
                Main.Instance.UI.Feed.Say("마녀", Rules.chatter.curse[Math.Min(1, Rules.chatter.curse.Length - 1)], 1.6f);
                Main.Instance.UI.Feed.ShowBanner((_fixSeat + 1) + "P → " + FormTools.Name(target) + "!", BannerTone.Witch, 1.8f);
                Main.Instance.Units.SetMood(_fixSeat, FaceMood.Hurt, 1.6f);
            }
        }

        if (boss.Phase == BattlePhase.Closing && boss.Progress < 0.05) Main.Instance.UI.Feed.ShowBanner("봉인 성공!", BannerTone.Good, 0.9f);
    }

    // ---- 부위 보상 ----

    private void BeginReward()
    {
        Phase = Step.Reward;
        Body body = Journey.Body;
        for (int i = 0; i < 2; i++)
        {
            _locked[i] = body.Full(i);
            _cursor[i] = _locked[i] ? -1 : Array.FindIndex(Rules.parts, p => !body.Has(i, p.id));
            _direction[i] = 0;
        }

        Main.Instance.UI.Feed.HideIntro();
        Main.Instance.UI.Feed.ShowBanner(IsBoss ? "봉인 보상!" : "관문 돌파!", BannerTone.Good, 1.2f);
        Main.Instance.Audio.Play(SoundId.Win);
        Main.Instance.Input.ClearGameplay();
        PaintReward();
    }

    private void TickReward(InputFrame a, InputFrame b, GameFlowSystem flow)
    {
        bool changed = Choose(0, a) | Choose(1, b);
        if (changed) PaintReward();
        if (!_locked[0] || !_locked[1]) return;

        string left = _cursor[0] < 0 ? null : Rules.parts[_cursor[0]].id;
        string right = _cursor[1] < 0 ? null : Rules.parts[_cursor[1]].id;
        if (!Journey.Claim(left, right)) return;

        UIFeed feed = Main.Instance.UI.Feed;
        feed.ClearBoard();
        feed.BoardVisible = false;
        feed.ShowBanner("부위 결합!  " + PartsLine(), BannerTone.Good, 1.6f);
        Main.Instance.Audio.Play("hit");
        Main.Instance.Audio.Play("cartUpgrade");
        if (Journey.Body.Restored) feed.ShowBanner("10 / 10 · 진엔딩 조건 완성!", BannerTone.Good, 2f);
        RefreshAppearance();

        if (Journey.Phase == JourneyPhase.Play)
        {
            // 결계 봉인 보상: 결계가 이어진다.
            Phase = Step.Play;
            Main.Instance.Input.ClearGameplay();
            Journey.Release();
            return;
        }

        ShowResult(flow);
    }

    private bool Choose(int seat, InputFrame input)
    {
        if (_locked[seat]) return false;

        Body body = Journey.Body;
        int n = Rules.parts.Length;
        int delta = Math.Sign(input.X);
        bool changed = false;
        if (delta != 0 && _direction[seat] != delta)
        {
            int guard = 0;
            do
            {
                _cursor[seat] = (_cursor[seat] + n + delta) % n;
            }
            while (body.Has(seat, Rules.parts[_cursor[seat]].id) && ++guard < n);

            Main.Instance.Audio.Play("dialTick");
            changed = true;
        }

        _direction[seat] = delta;
        if (input.Pressed)
        {
            _locked[seat] = true;
            Main.Instance.Audio.Play("confirm");
            changed = true;
        }

        return changed;
    }

    private void PaintReward()
    {
        UIFeed feed = Main.Instance.UI.Feed;
        feed.ClearBoard();
        feed.BoardVisible = true;
        feed.Post("<b>돌려받을 신체 부위</b>   " + (Journey.Body.Parts[0].Count + Journey.Body.Parts[1].Count) + " / 10");
        for (int i = 0; i < 2; i++)
        {
            string key = i == 0 ? "A D · SPACE" : "← → · ENTER";
            string who = (i + 1) + "P";
            if (_cursor[i] < 0)
            {
                feed.Post(who + "  다섯 부위 완성 · 보너스");
                continue;
            }

            Part part = Rules.parts[_cursor[i]];
            feed.Post(who + "  " + (_locked[i] ? part.name + " 확정" : "<  " + part.name + "  >   " + key));
            feed.Post("     " + part.summary);
        }
    }

    // 부위 현황 한 줄(HUD, 보상)
    public string PartsLine()
    {
        if (Journey == null) return "";
        Body body = Journey.Body;
        return "1P " + body.Parts[0].Count + "/5 · 2P " + body.Parts[1].Count + "/5";
    }

    // ---- 결과 ----

    private void ShowResult(GameFlowSystem flow)
    {
        Phase = Step.Result;
        _resultAge = 0f;
        _wantNext = false;
        UIFeed feed = Main.Instance.UI.Feed;
        feed.HideIntro();
        feed.ClearBoard();
        feed.BoardVisible = true;
        Mutation change = Journey.Changed;
        bool won = Journey.Result == Outcome.Won;
        if (change != null)
        {
            Main.Instance.Audio.Play(SoundId.Lose);
            feed.ShowBanner((change.seat + 1) + "P " + change.name + "(으)로 변이!", BannerTone.Witch, 2f);
            feed.Say("마녀", Rules.chatter.Tease(change.id), 2.2f);
            feed.Post("<b>리버스 인외 변이 · " + (change.seat + 1) + "P " + change.name + "</b>");
            feed.Post("약점: " + change.penalty);
            feed.Post("능력: " + change.twist);
            feed.Post(change.keyCue + " → " + change.action);
            Main.Instance.Units.SetMood(change.seat, FaceMood.Hurt, 1.6f);
        }
        else
        {
            if (!won) Main.Instance.Audio.Play(SoundId.Lose);
            feed.Post(won ? "<b>관문 돌파!</b>" : "<b>다음 기회에!</b>");
            feed.Post("신체 부위 " + PartsLine());
        }

        feed.Post("SPACE 또는 ENTER · 다음 관문");
        SyncForms(true);
    }

    private void ShowRetry()
    {
        Phase = Step.Retry;
        _resultAge = 0f;
        _wantNext = false;
        UIFeed feed = Main.Instance.UI.Feed;
        Main.Instance.Audio.Play(SoundId.Lose);
        feed.ShowBanner("결계가 닫혔어요", BannerTone.Bad, 2.4f);
        feed.Flash(0.9f, 0.15f, 0.2f, 0.55f, 0.8f);
        Main.Instance.Units.SetMood(-1, FaceMood.Cry, 0f);
        feed.ClearBoard();
        feed.BoardVisible = true;
        feed.Post("<b>결계 봉쇄 · 시간 초과</b>");
        feed.Post("재도전은 결계에 들어온 때의 몸으로 시작해요.");
        feed.Post("SPACE 또는 ENTER · 마녀전 다시 도전");
    }

    // ---- 형태(외형) ----

    // 원정의 형태(결계에서는 교정된 도구)를 플레이어 데이터에 옮기고 바뀌었으면 외형을 다시 만든다.
    private void SyncForms(bool force)
    {
        if (Journey == null) return;

        PlayerData[] players = Main.Instance.Data.Players;
        bool changed = false;
        for (int i = 0; i < 2 && i < players.Length; i++)
        {
            string id = Journey.Form(i);
            if (players[i].FormId == id && _shownForms[i] == id) continue;
            players[i].SetForm(id, false);
            _shownForms[i] = id;
            changed = true;
        }

        if (changed || force) RefreshAppearance();
    }

    private static void RefreshAppearance()
    {
        Main.Instance.Units.RefreshAppearance();
    }

    // ---- 화면 규칙 갱신과 소리 ----

    private void SyncViews(float deltaTime, GameFlowSystem flow)
    {
        RunFlow run = flow.Run;
        for (int i = 0; i < run.SlotCount; i++)
        {
            switch (run.GetRule(i))
            {
                case CartRule cart: cart.Sync(deltaTime); break;
                case ForgeRule forge: forge.Sync(deltaTime); break;
                case PrisonRule prison: prison.Sync(deltaTime); break;
                case BoardRule board: board.Sync(deltaTime); break;
            }
        }

        IMinigameRule active = run.GetRule(run.ActiveSlot);
        string hint = Phase == Step.Play ? active?.Hint : null;
        if (hint != null && hint != _lastHint) flow.Stages.Log(hint + " · 남은 " + Journey.TimeLeft.ToString("0.0") + "초");
        _lastHint = hint;
    }

    private void PlaySounds()
    {
        GameAudioSystem audio = Main.Instance.Audio;
        for (int i = 0; i < _sounds.Count; i++) audio.Play(_sounds[i]);
        _sounds.Clear();
    }

    // ---- HUD와 결계 연출이 읽는 값 ----

    public float TimeLeft => Journey != null ? (float)Journey.TimeLeft : 0f;

    public string FreezeText
    {
        get
        {
            FreezeClock clock = Journey?.Boss?.Freeze ?? Journey?.ActiveCart?.Freeze ?? Journey?.ActiveClassic?.Freeze;
            if (clock != null)
            {
                if (clock.Owner >= 0) return "시간 정지 " + Math.Ceiling(clock.Remaining).ToString("0") + "초";
                int charges = clock.Charges[0] + clock.Charges[1];
                return charges > 0 ? "시간 정지 " + charges + "회(Q·/)" : null;
            }

            Match match = Journey?.ActiveBranch;
            if (match != null && match.FreezeLeft > 0) return "시간 정지 " + Math.Ceiling(match.FreezeLeft).ToString("0") + "초";
            return null;
        }
    }

    // HUD 아래 상태 줄: 부위, 변이, 시간 정지
    public string StatusLine
    {
        get
        {
            if (Journey == null) return null;
            Body body = Journey.Body;
            string line = "신체 부위 " + PartsLine();
            for (int i = 0; i < 2; i++)
            {
                if (body.Mutations[i] == null) continue;
                line += " · " + (i + 1) + "P 변이 " + Rules.GetMutation(body.Mutations[i]).name;
            }

            string freeze = FreezeText;
            if (freeze != null) line += " · " + freeze;
            return line;
        }
    }

    public bool Playing => Phase == Step.Play;

    // 결계 다음 회전 예고 막대(0~1). 없으면 -1
    public float TurnFill
    {
        get
        {
            if (!IsBoss || Boss.Phase != BattlePhase.Active) return -1f;
            if (Boss.Warning) return (float)Math.Min(1.0, Boss.WarningTime / 1.82);
            double limit = Boss.VisitLimit;
            return limit > 0 ? (float)Math.Max(0.0, Math.Min(1.0, 1.0 - Boss.VisitTime / limit)) : -1f;
        }
    }

    // 결계 회전 중 전경(WitchOverview) 시각. 회전 중이 아니면 -1
    public float OverviewTime
    {
        get
        {
            if (!IsBoss || Boss.Phase != BattlePhase.Turn) return -1f;
            return WitchHouse.TurnOverviewStart + (float)Boss.Progress * (WitchHouse.TurnFogFull - WitchHouse.TurnOverviewStart);
        }
    }

    public int TurnFrom => _turnFrom < 0 ? ActiveSector : _turnFrom;
    public int TurnTo => _turnTo < 0 ? ActiveSector : _turnTo;

    // 결계 안개(회전 중)
    public float FogCover
    {
        get
        {
            if (!IsBoss) return 0f;
            if (Boss.Phase == BattlePhase.Turn) return 1f - 0.78f * (float)Math.Sin(Math.PI * Boss.Progress);
            return 0f;
        }
    }

    // 마녀가 주문을 거는 중(형태 교정)
    public bool Casting => IsBoss && (Boss.FixSeat >= 0 || Boss.Warning);

    // 결계 승리 연출 중 카메라가 마녀 쪽으로 다가가는 정도
    public float FinalePush
    {
        get
        {
            if (!IsBoss || Boss.Phase != BattlePhase.Finishing && Boss.Phase != BattlePhase.Won) return 0f;
            float t = Math.Max(0f, Math.Min(1f, ((float)Boss.EndTime - 0.14f) / 0.64f));
            return t * t * (3f - 2f * t);
        }
    }

    // 결계 구역 상태(HUD)
    public string Sectors(RunFlow run)
    {
        if (!IsBoss) return null;
        string text = "";
        for (int i = 0; i < 3; i++)
        {
            BossRoom.Sector sector = Boss.Sectors[i];
            IMinigameRule rule = run.GetRule(i);
            string mark = i == Boss.Stage ? "▶ " : "   ";
            string state = Math.Min(sector.Complete, Boss.Needed) + "/" + Boss.Needed + (sector.Sealed ? " ✓" : "");
            text += (i > 0 ? "    " : "") + mark + (rule != null ? rule.Name : RunFlow.StageNames[i]) + " " + state;
        }

        return text;
    }

    // 개발용(F2 성공, F3 실패): 지금 관문(결계)을 강제로 끝낸다.
    // 성공: 판정 패키지에 강제 성공이 없어, 지금 방(결계면 결계 전체)의 결과(Result)를 리플렉션으로 Won으로 바꾼다.
    //       다음 TickPlay에서 Journey.Tick이 그 결과를 읽어 평소처럼 부위 고르기·다음 관문(결계는 엔딩)으로 넘어간다.
    // 실패: 시간을 크게 흘려보내 시간 초과로 끝낸다.
    public void Force(MinigameResult result)
    {
        if (Phase != Step.Play || Journey == null) return;
        if (result == MinigameResult.Failure)
        {
            for (int i = 0; i < 400 && Journey.Phase == JourneyPhase.Play; i++) Journey.Tick(1.0, default, default);
            return;
        }

        object room = (object)Journey.Boss ?? (object)Journey.Cart ?? (object)Journey.Classic ?? Journey.Branch;
        if (room == null) return;

        System.Reflection.PropertyInfo property = room.GetType().GetProperty("Result");
        System.Reflection.MethodInfo setter = property?.GetSetMethod(true);
        if (setter == null) return;

        setter.Invoke(room, new object[] { CoopHell.Outcome.Won });
        Main.Instance.Flow.Stages.Log("[개발] " + RoomTitle(Main.Instance.Flow.Run) + " 강제 성공");
    }
}
