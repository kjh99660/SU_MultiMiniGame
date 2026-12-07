using System;

public enum WitchPhase
{
    Idle,
    Countdown,
    Active,
    Turn,
    Closing,
    Finishing,
    Won,
    Lost
}

public enum WitchTalkKind
{
    // "너무 쉬운가?" → "다른 게임으로!"
    Turn,
    // "제법인데? 그럼 이건 어때?" → "리버스 인외!"
    Curse
}

// 마녀의 회전 결계(보스). 프로토타입 HTML의 bossBattle을 옮겼다. GameFlowSystem이 소유한다.
// - 제한시간 90초. 광산, 대장간, 지하 감옥 세 구역이 원형으로 놓이고 정면 구역 하나만 진행된다.
// - 구역마다 2회, 총 6회를 완료하면 승리. 시간이 다 되면 패배.
// - 한 구역에 오래 머물거나(11.5초, 대장간 17초, 광차는 1회 성공 뒤 22초) 광차 밖 구역에서 완료가 나오면 마녀가 예고 후 아직 덜 깬 옆 구역으로 결계를 돌린다.
//   지하 감옥 간수 야바위 중에는 돌지 않는다(IRuleForms.HoldsTurn).
// - 마녀는 최대 3번 저주를 걸어 한 플레이어를 그 구역의 프랍으로 바꾼다(강화 유지). 구역 규칙은 지금 형태로 판정한다(새 시안).
// - 세 구역을 다 깨면 「원래 모습으로!」(두 사람이 검과 지팡이로) → 「합동 공격!」 → 「결계 돌파!」
// - 결계가 돌 때는 안개 속에 결계 전경이 보이고 마녀가 다음 구역을 가리킨다(FogCover, OverviewTime → GameFlowSystem의 WitchOverview).
// 구역 규칙은 RunFlow의 칸 0~2에 있다. 상태가 바뀌면 이벤트로 알리고, 처리는 FlowEventHandler가 한다.
public sealed class WitchHouse
{
    public const float Duration = 90f;
    // 결계 회전(개발 담당 지시 2026-12-07): 안개가 덮임 → 안개 속에 결계 전경 → 마녀가 다음 구역으로 몸을 돌려 가리킴 → 안개가 다시 덮임 → 새 구역
    // 회전 중에는 남은 시간이 흐르지 않는다(TickActive를 거치지 않음).
    public const float TurnDuration = 2.75f;
    public const float TurnOverviewStart = 0.55f;
    public const float TurnRotateStart = 1.0f;
    public const float TurnRotateEnd = 2.0f;
    public const float TurnFogBack = 2.2f;
    public const float TurnFogFull = 2.6f;
    // 전경을 보는 동안 남는 옅은 안개
    private const float TurnFogThin = 0.22f;
    // HellDemoTransform3D.victoryTimeline
    private const float FinaleDuration = 3.12f;
    private const float FinaleBind = 0.88f;
    private const float FinaleAttack = 1.6f;
    private const float FinaleImpact = 2.05f;
    // 새 구역 카운트다운 3 → 1을 1.2초에
    private const float CountDuration = 1.2f;
    private const float CloseDuration = 0.9f;
    private const float TurnWarning = 1.82f;
    // 저주는 구역에 들어와 1초 넘게 플레이한 뒤에만
    private const float ClosePlayBeforeCurse = 1f;
    private const float CurseWarning = 1.76f;
    private const float CommandDuration = 1.22f;
    // 새 구역 카운트다운 처음에 안개가 걷히는 시간
    private const float FogClear = 0.85f;
    // HellDemoTransform3D.timeline
    private const float SpellStart = 0.72f;
    private const float SpellCast = 1.04f;
    private const float SpellImpact = 1.34f;
    private const float SpellBind = 4.05f;
    private const float SpellDuration = 5.4f;

    public WitchPhase Phase = WitchPhase.Idle;
    public float TimeLeft;
    private float _fogClearTime = FogClear;
    // 정면 구역(= RunFlow 칸 번호)
    public int Sector;

    private readonly Random _random;
    private readonly int[] _visits = new int[RunFlow.RoomCount];
    private readonly bool[] _waiting = new bool[2];
    private float _elapsed;
    private float _countdownLeft;
    private float _visitTime;
    private int _turnCount = -1;
    private int _visitUnits;

    private int _turnFrom;
    private int _turnTo;
    private float _turnProgress;
    private float _closeProgress;
    private float _endTime;

    private bool _hasTalk;
    private WitchTalkKind _talkKind;
    private int _talkStep;
    private float _talkStart;
    private float _talkDuration;
    private int _talkTo;

    private bool _spellActive;
    private float _spellTime;
    private int _spellPlayer;
    private string _spellForm;
    private int _spellCount;
    private float _lastSpellAt;
    private float _nextSpellAt;
    private int _spellAt;

    private MinigameResult _forced;
    // 효과음용: 카운트다운 숫자, 완료 횟수
    private int _countShown;
    private int _doneHeard;

    public WitchHouse(Random random)
    {
        _random = random;
    }

    public bool IsActive => Phase != WitchPhase.Idle && Phase != WitchPhase.Won && Phase != WitchPhase.Lost;

    // 구역별 미션 번호를 무작위로 고른다.
    // 새 시안 tasks: 광산 3종, 대장간 1종(펄펄 대장간), 지하 감옥 3종(PrisonRule은 순서만 다름)
    public int PickMode(int sector)
    {
        return sector == 1 ? 0 : _random.Next(3);
    }

    public void Begin()
    {
        Phase = WitchPhase.Countdown;
        TimeLeft = Duration;
        Sector = 0;
        _elapsed = 0f;
        _countdownLeft = CountDuration;
        _fogClearTime = FogClear;
        _visitTime = 0f;
        _visitUnits = 0;
        for (int i = 0; i < _visits.Length; i++) _visits[i] = i == 0 ? 1 : 0;
        _waiting[0] = _waiting[1] = false;
        _hasTalk = false;
        _spellActive = false;
        _spellCount = 0;
        _lastSpellAt = 0f;
        _nextSpellAt = 27f;
        _spellAt = 1 + _random.Next(3);
        _endTime = 0f;
        _forced = MinigameResult.None;
        _countShown = 0;
        _doneHeard = 0;
    }

    private static void Play(string sound)
    {
        Main.Instance.Audio.Play(sound);
    }

    public void Stop()
    {
        Phase = WitchPhase.Idle;
        _spellActive = false;
        _hasTalk = false;
    }

    // 개발용. 다음 Tick에 승패를 낸다.
    public void Force(MinigameResult result)
    {
        if (IsActive) _forced = result;
    }

    // 마녀가 말하거나 저주를 거는 중(마녀 모델 손짓)
    public bool Casting => _hasTalk || _spellActive;

    // 결계 안개 덮임 정도(0 = 없음, 1 = 다 덮임)
    public float FogCover
    {
        get
        {
            if (!IsActive) return 0f;
            if (Phase == WitchPhase.Turn) return TurnFog(_turnProgress * TurnDuration);
            if (Phase == WitchPhase.Countdown && _fogClearTime < FogClear) return 1f - _fogClearTime / FogClear;
            return 0f;
        }
    }

    private static float TurnFog(float t)
    {
        if (t < TurnOverviewStart) return t / TurnOverviewStart;
        if (t < TurnOverviewStart + 0.35f) return 1f - (1f - TurnFogThin) * (t - TurnOverviewStart) / 0.35f;
        if (t < TurnFogBack) return TurnFogThin;
        if (t < TurnFogFull) return TurnFogThin + (1f - TurnFogThin) * (t - TurnFogBack) / (TurnFogFull - TurnFogBack);
        return 1f;
    }

    // 결계 전경을 보여 줄 회전 시각(초). 전경을 보여 주지 않을 때는 -1
    public float OverviewTime
    {
        get
        {
            if (Phase != WitchPhase.Turn) return -1f;
            float t = _turnProgress * TurnDuration;
            return t >= TurnOverviewStart ? t : -1f;
        }
    }

    public int TurnFrom => _turnFrom;
    public int TurnTo => _turnTo;

    // 다음 회전까지 남은 시간(HUD 막대). 돌 곳이 없거나 진행 중이 아니면 -1
    public float NextTurnIn(RunFlow run)
    {
        if (Phase != WitchPhase.Active || run == null || WardenRound(run) || !AnyOtherUncleared(run)) return -1f;
        return Math.Max(0f, VisitLimit(run) - _visitTime);
    }

    public float TurnSpan(RunFlow run) => VisitLimit(run);

    // 새 시안 visitLimit: 대장간 17초, 나머지 11.5초. 광차 구역은 한 번 성공한 뒤 22초(이전의 최소 20초 지시는 새 시안으로 대체)
    private float VisitLimit(RunFlow run)
    {
        if (Sector == 0)
        {
            IMinigameRule mine = run?.GetRule(0);
            if (mine != null && mine.Complete == 1) return 22f;
        }

        return Sector == 1 ? 17f : 11.5f;
    }

    private bool WardenRound(RunFlow run)
    {
        return run.GetRule(Sector) is IRuleForms forms && forms.HoldsTurn;
    }

    private static bool IsCleared(RunFlow run, int sector)
    {
        IMinigameRule rule = run.GetRule(sector);
        return rule == null || rule.Complete >= rule.Needed;
    }

    private static int TotalDone(RunFlow run)
    {
        int total = 0;
        for (int i = 0; i < run.SlotCount; i++)
        {
            IMinigameRule rule = run.GetRule(i);
            total += Math.Min(rule.Complete, rule.Needed);
        }

        return total;
    }

    private static int TotalNeeded(RunFlow run)
    {
        int total = 0;
        for (int i = 0; i < run.SlotCount; i++) total += run.GetRule(i).Needed;
        return total;
    }

    public void Tick(float deltaTime, RunFlow run, PlayerInput p1, PlayerInput p2, string[] formIds, GameFlowSystem flow)
    {
        if (!IsActive) return;

        if (_forced != MinigameResult.None)
        {
            bool won = _forced == MinigameResult.Success;
            _forced = MinigameResult.None;
            if (won && Phase != WitchPhase.Finishing) EnterFinishing();
            else if (!won) Finish(false, flow);
            return;
        }

        _elapsed += deltaTime;
        if (_hasTalk && _talkStep == 1 && _elapsed - _talkStart >= _talkDuration) _hasTalk = false;

        switch (Phase)
        {
            case WitchPhase.Finishing:
                AdvanceFinale(deltaTime, flow);
                if (_endTime >= FinaleDuration) Finish(true, flow);
                return;

            case WitchPhase.Turn:
                _turnProgress = Math.Min(1f, _turnProgress + deltaTime / TurnDuration);
                if (_turnProgress < 1f) return;

                Sector = _turnTo;
                _visits[Sector]++;
                Phase = WitchPhase.Countdown;
                _countdownLeft = CountDuration;
                _fogClearTime = 0f;
                flow.Enqueue(new WitchSectorEnteredEvent { Sector = Sector });
                return;

            case WitchPhase.Countdown:
                _fogClearTime = Math.Min(FogClear, _fogClearTime + deltaTime);
                _countdownLeft = Math.Max(0f, _countdownLeft - Math.Min(deltaTime, 0.5f));
                int count = (int)Math.Ceiling(3f * _countdownLeft / CountDuration - 1e-4f);
                if (count > 0 && count != _countShown)
                {
                    _countShown = count;
                    Play(SoundId.Count);
                    Main.Instance.UI.Feed.ShowBanner(count.ToString(), BannerTone.Normal, 0.9f);
                }

                if (_countdownLeft <= 0f) EnterActive(run, p1, p2);
                return;

            case WitchPhase.Closing:
                AdvanceSpell(deltaTime, flow);
                _closeProgress = Math.Min(1f, _closeProgress + deltaTime / CloseDuration);
                if (_closeProgress < 1f || _spellActive) return;

                if (TotalDone(run) >= TotalNeeded(run)) EnterFinishing();
                else StartTurn(run, flow);
                return;
        }

        TickActive(deltaTime, run, p1, p2, formIds, flow);
    }

    private void TickActive(float deltaTime, RunFlow run, PlayerInput p1, PlayerInput p2, string[] formIds, GameFlowSystem flow)
    {
        IMinigameRule rule = run.GetRule(Sector);
        if (rule == null) return;

        // 구역에 들어설 때 누르고 있던 키는 한 번 뗄 때까지 받지 않는다.
        if (_waiting[0]) _waiting[0] = p1.HasAny;
        if (_waiting[1]) _waiting[1] = p2.HasAny;
        PlayerInput a = _waiting[0] ? default : p1;
        PlayerInput b = _waiting[1] ? default : p2;

        bool earned = IsCleared(run, Sector);
        if (!earned)
        {
            float step = Math.Min(deltaTime, TimeLeft);
            TimeLeft = Math.Max(0f, TimeLeft - deltaTime);
            _visitTime += deltaTime;
            rule.Tick(step, a, b);
        }

        int done = TotalDone(run);
        if (done > _doneHeard)
        {
            _doneHeard = done;
            Play(SoundId.Coin);
        }

        AdvanceSpell(deltaTime, flow);

        if (TimeLeft <= 0f && TotalDone(run) < TotalNeeded(run))
        {
            Finish(false, flow);
            return;
        }

        if (_spellActive)
        {
            if (IsCleared(run, Sector) && _spellTime >= SpellBind) StartClosing(run, flow);
            return;
        }

        if (_hasTalk && _talkKind == WitchTalkKind.Curse && _talkStep == 0)
        {
            if (_elapsed - _talkStart >= _talkDuration) StartSpell(run, formIds, flow);
            return;
        }

        if (IsCleared(run, Sector))
        {
            StartClosing(run, flow);
            return;
        }

        bool warden = WardenRound(run);
        if (warden && _hasTalk && _talkKind == WitchTalkKind.Turn && _talkStep == 0) _hasTalk = false;
        if (_hasTalk && _talkKind == WitchTalkKind.Turn && _talkStep == 0)
        {
            if (_elapsed - _talkStart >= _talkDuration) StartTurn(run, flow);
            return;
        }

        bool canTurn = !warden && AnyOtherUncleared(run);
        float limit = VisitLimit(run);
        bool dueForTurn = canTurn && _visitTime >= limit - TurnWarning;

        // 회전 예고 3초 전부터 1초마다 째깍
        int count = canTurn ? (int)Math.Ceiling(limit - TurnWarning - _visitTime) : -1;
        if (count >= 1 && count <= 3 && count != _turnCount) Play(SoundId.Count);
        _turnCount = count;
        if (SpellReady(run) && (_spellCount == 0 || !dueForTurn)) Announce(WitchTalkKind.Curse, CurseWarning, Sector, flow);
        // 광차 밖 구역은 한 번 성공하면 바로 돈다(새 시안)
        else if (dueForTurn || canTurn && Sector != 0 && rule.Complete > _visitUnits) AnnounceTurn(run, TurnWarning, flow);
    }

    private bool AnyOtherUncleared(RunFlow run)
    {
        for (int i = 0; i < run.SlotCount; i++)
        {
            if (i != Sector && !IsCleared(run, i)) return true;
        }

        return false;
    }

    private void EnterActive(RunFlow run, PlayerInput p1, PlayerInput p2)
    {
        Phase = WitchPhase.Active;
        _countShown = 0;
        Play(SoundId.Go);
        Main.Instance.UI.Feed.ShowBanner("시작!", BannerTone.Normal, 0.8f);
        _visitTime = 0f;
        IMinigameRule rule = run.GetRule(Sector);
        _visitUnits = rule != null ? rule.Complete : 0;
        _waiting[0] = p1.HasAny;
        _waiting[1] = p2.HasAny;
    }

    // 아직 덜 깬 옆 구역 중 방문이 가장 적은 곳. 없으면 -1
    private int TurnDestination(RunFlow run)
    {
        int best = -1;
        int fewest = int.MaxValue;
        int candidates = 0;
        int[] directions = { -1, 1 };
        int[] picks = new int[2];

        for (int i = 0; i < directions.Length; i++)
        {
            int to = (Sector + directions[i] + RunFlow.RoomCount) % RunFlow.RoomCount;
            if (IsCleared(run, to)) continue;

            if (_visits[to] < fewest)
            {
                fewest = _visits[to];
                candidates = 0;
            }

            if (_visits[to] == fewest) picks[candidates++] = to;
        }

        if (candidates > 0) best = picks[_random.Next(candidates)];
        return best;
    }

    private void Announce(WitchTalkKind kind, float seconds, int to, GameFlowSystem flow)
    {
        _hasTalk = true;
        _talkKind = kind;
        _talkStep = 0;
        _talkStart = _elapsed;
        _talkDuration = seconds;
        _talkTo = to;
        flow.Enqueue(new WitchTalkEvent { Kind = kind, Step = 0 });
    }

    private void AnnounceTurn(RunFlow run, float seconds, GameFlowSystem flow)
    {
        int destination = TurnDestination(run);
        if (destination < 0) return;

        Announce(WitchTalkKind.Turn, seconds, destination, flow);
    }

    private void Command(GameFlowSystem flow)
    {
        _talkStep = 1;
        _talkStart = _elapsed;
        _talkDuration = CommandDuration;
        flow.Enqueue(new WitchTalkEvent { Kind = _talkKind, Step = 1 });
    }

    private void StartTurn(RunFlow run, GameFlowSystem flow)
    {
        if (!_hasTalk || _talkKind != WitchTalkKind.Turn)
        {
            int destination = TurnDestination(run);
            if (destination < 0)
            {
                EnterFinishing();
                return;
            }

            Announce(WitchTalkKind.Turn, 0f, destination, flow);
        }

        Command(flow);
        _turnFrom = Sector;
        _turnTo = _talkTo;
        _turnProgress = 0f;
        Phase = WitchPhase.Turn;
        // 프로토타입: 다음 칸(+1)으로 돌면 turnLeft
        bool forward = (_turnTo - _turnFrom + RunFlow.RoomCount) % RunFlow.RoomCount == 1;
        Play(forward ? SoundId.TurnLeft : SoundId.TurnRight);
    }

    private void EnterFinishing()
    {
        Phase = WitchPhase.Finishing;
        _hasTalk = false;
        _endTime = 0f;
        Play(SoundId.WardBreak);
        Main.Instance.UI.Feed.ShowBanner("원래 모습으로!", BannerTone.Good, FinaleAttack);
    }

    // 결계 돌파 때 카메라가 마녀 쪽으로 다가가는 정도(프로토타입 push: 0.14초부터 0.64초 동안 부드럽게)
    public float FinalePush
    {
        get
        {
            if (Phase != WitchPhase.Finishing && Phase != WitchPhase.Won) return 0f;
            float t = Math.Max(0f, Math.Min(1f, (_endTime - 0.14f) / 0.64f));
            return t * t * (3f - 2f * t);
        }
    }

    // 마지막 연출: 0.88초에 두 사람이 원래 모습(검·지팡이, 강화 유지)으로, 1.6초 합동 공격, 2.05초 결계 돌파
    private void AdvanceFinale(float deltaTime, GameFlowSystem flow)
    {
        float before = _endTime;
        _endTime = Math.Min(FinaleDuration, _endTime + deltaTime);
        if (before < FinaleBind && _endTime >= FinaleBind)
        {
            Play(SoundId.Note(2));
            flow.Enqueue(new WitchFinaleBoundEvent());
        }

        if (before < FinaleAttack && _endTime >= FinaleAttack)
        {
            Play(SoundId.Spell);
            Main.Instance.UI.Feed.ShowBanner("합동 공격!", BannerTone.Good, FinaleImpact - FinaleAttack);
        }

        if (before < FinaleImpact && _endTime >= FinaleImpact)
        {
            Play(SoundId.Hit);
            Main.Instance.UI.Feed.ShowBanner("결계 돌파!", BannerTone.Good, FinaleDuration - FinaleImpact + 0.6f);
            Main.Instance.UI.Feed.Flash(1f, 0.86f, 0.45f, 0.55f, 0.5f);
        }
    }

    private void StartClosing(RunFlow run, GameFlowSystem flow)
    {
        if (AnyOtherUncleared(run))
        {
            float closeTime = _spellActive ? Math.Max(CloseDuration, SpellDuration - _spellTime) : CloseDuration;
            if (!_hasTalk) AnnounceTurn(run, closeTime, flow);
            else _talkDuration = Math.Min(_talkDuration, _elapsed - _talkStart + closeTime);
        }

        Phase = WitchPhase.Closing;
        _closeProgress = 0f;
        Play(SoundId.CartShut);
    }

    private bool SpellReady(RunFlow run)
    {
        if (_visitTime < ClosePlayBeforeCurse || _spellCount >= 3 || IsCleared(run, Sector) || TimeLeft <= CurseWarning + SpellDuration) return false;

        float activeTime = Duration - TimeLeft;
        int done = TotalDone(run);
        if (_spellCount == 0) return done >= _spellAt || activeTime >= _nextSpellAt;

        bool finalSealReady = _spellCount == 1 && done == TotalNeeded(run) - 1 && activeTime - _lastSpellAt >= 14f;
        return finalSealReady || activeTime >= _nextSpellAt;
    }

    // 프로토타입의 createSpell: 무작위 플레이어를 그 구역의 프랍 중 하나로 바꾼다. 바꿀 것이 없으면 다른 플레이어
    private void StartSpell(RunFlow run, string[] formIds, GameFlowSystem flow)
    {
        Command(flow);

        int player = _random.Next(2);
        string form = FormCatalog.PickRandomForm(Sector, formIds, _random, ref player);

        _spellActive = form != null;
        if (_spellActive) Play(SoundId.WitchCurse);
        _spellPlayer = player;
        _spellForm = form;
        _spellTime = SpellStart;
        IMinigameRule rule = run.GetRule(Sector);
        _visitUnits = rule != null ? rule.Complete : 0;
        _visitTime = Math.Min(_visitTime, VisitLimit(run) - 4.5f);
        _spellCount++;
        _lastSpellAt = Duration - TimeLeft;
        _nextSpellAt = _lastSpellAt + 18f + (float)_random.NextDouble() * 5f;
    }

    private void AdvanceSpell(float deltaTime, GameFlowSystem flow)
    {
        if (!_spellActive) return;

        float before = _spellTime;
        _spellTime = Math.Min(SpellDuration, _spellTime + deltaTime);
        if (before < SpellCast && _spellTime >= SpellCast) Play(SoundId.Spell);
        if (before < SpellImpact && _spellTime >= SpellImpact) Play(SoundId.Hit);
        if (before < SpellBind && _spellTime >= SpellBind) Play(SoundId.Note(2));
        if (before < SpellBind && _spellTime >= SpellBind)
        {
            flow.Enqueue(new WitchCurseBoundEvent { Player = _spellPlayer, FormId = _spellForm });
        }

        if (_spellTime >= SpellDuration) _spellActive = false;
    }

    private void Finish(bool won, GameFlowSystem flow)
    {
        Phase = won ? WitchPhase.Won : WitchPhase.Lost;
        _spellActive = false;
        _hasTalk = false;
        flow.Enqueue(new BossFinishedEvent { Won = won });
    }

    public string Status(RunFlow run)
    {
        return "남은 " + TimeLeft.ToString("0.0") + "초 · 구역 " + RunFlow.StageNames[Sector] + " · 완료 " + TotalDone(run) + "/" + TotalNeeded(run);
    }
}
