using System;
using System.Collections.Generic;
using System.Reflection;

public enum GamePhase
{
    Initializing,
    Ready,
    ChangingScene,
    Transitioning,
    // 방 사이 연출(강화, 승리·패배 변신, 패배 장면)
    Sequence,
    // 인트로·아웃트로 컷씬(CutsceneFlow)
    Cutscene,
    Playing,
    Stopped
}

// 게임 흐름을 관리한다. 캠페인 진행(RunFlow), 마녀의 회전 결계(WitchHouse), 아케이드 원정(ArcadeFlow), 컷씬(TransitionFlow), 연출(SequenceFlow)을 소유하고 Tick에서 구동한다.
// 어느 모드로 진행할지는 RunStartRequestedEvent 처리 때 Main.Mode를 읽어 Mode에 둔다.
//
// 흐름 이벤트 큐
// - 프레임 중에 생긴 일은 IFlowEvent로 만들어 Enqueue로 쌓아 두고, Tick 끝에서 한 번에 처리한다.
// - 처리 메서드는 모두 FlowEventHandler(EventHandler.cs)에 있고, Initialize 때 리플렉션으로 연결한다.
// - 이벤트 처리 중에는 새 이벤트를 발행할 수 없다. Enqueue가 거부하고 오류 로그를 남긴다.
// - 구독형 이벤트 버스가 아니다. 이벤트 하나는 처리 메서드 하나로만 간다.
public sealed class GameFlowSystem
{
    public bool IsInitialized;
    public GamePhase Phase = GamePhase.Stopped;

    public GameMode Mode;
    public RunFlow Run;
    public WitchHouse Witch;
    // 스토리 원정(캠페인). 기획 패키지 CoopHell의 원정 규칙을 진행한다.
    public readonly StoryFlow Story = new StoryFlow();
    // 결계 전경(진입 연출과 회전 때 안개 속에 보이는 모형)
    public readonly WitchOverview Overview = new WitchOverview();
    private bool _overviewShown;
    private static readonly List<RuleVisual> NoVisuals = new List<RuleVisual>();
    public ArcadeFlow Arcade;
    public TransitionFlow Transition;
    public SequenceFlow Sequence;
    public readonly CutsceneFlow Cutscene = new CutsceneFlow();
    public GameRunHelper Stages;
    public Random Random;

    private readonly Queue<IFlowEvent> _events = new Queue<IFlowEvent>();
    private readonly Dictionary<Type, Action<IFlowEvent>> _handlers = new Dictionary<Type, Action<IFlowEvent>>();
    private FlowEventHandler _eventHandler;
    private bool _isProcessing;
    private readonly List<RuleMarker> _markers = new List<RuleMarker>();
    private readonly List<RuleVisual> _visuals = new List<RuleVisual>();
    private readonly List<RuleArrow> _arrows = new List<RuleArrow>();
    private readonly List<RuleHitbox> _hitboxes = new List<RuleHitbox>();
    private readonly List<string> _sounds = new List<string>();
    private readonly List<RuleCue> _cues = new List<RuleCue>();
    // 잠깐 멈춤(타격감). 남은 동안 방 규칙을 진행하지 않는다.
    private float _hitstop;
    // 연출용 시계(마녀 모델이 떠다니는 박자). ESC 일시정지 중에는 멈춘다.
    private float _clock;
    private IMinigameRule _soundRule;
    private int _soundComplete;
    private string _lastHint;

    public bool IsPlaying => IsInitialized && Phase == GamePhase.Playing;

    // 게임플레이가 아니어도 1P·2P 입력을 받는 때: 컷씬(넘기기), 결계 패배 뒤 선택(아케이드)
    public bool WantsInput => IsInitialized && (Phase == GamePhase.Cutscene && Cutscene.IsPlaying || Phase == GamePhase.Sequence && Sequence.WantsInput);

    // ESC: 컷씬 중이면 건너뛴다. 건너뛰었으면 true
    public bool SkipCutscene()
    {
        if (!IsInitialized || Phase != GamePhase.Cutscene || !Cutscene.IsPlaying) return false;

        Cutscene.Skip(this);
        return true;
    }

    public void Initialize()
    {
        if (IsInitialized) return;

        Random = new Random();
        Stages = new GameRunHelper();
        Run = new RunFlow();
        Witch = new WitchHouse(Random);
        Arcade = new ArcadeFlow();
        Transition = new TransitionFlow();
        Transition.Initialize();
        Sequence = new SequenceFlow();
        // 기획 패키지 규칙(Resources/CoopHell/rules.json)
        StoryFlow.Rules = Stages.LoadStoryRules();

        RegisterHandlers();

        Phase = GamePhase.Initializing;
        IsInitialized = true;
    }

    // FlowEventHandler의 Handle(이벤트) 메서드를 이벤트 타입별로 연결한다.
    private void RegisterHandlers()
    {
        _eventHandler = new FlowEventHandler(this);
        _handlers.Clear();

        MethodInfo wrap = typeof(GameFlowSystem).GetMethod(nameof(Wrap), BindingFlags.NonPublic | BindingFlags.Static);
        MethodInfo[] methods = typeof(FlowEventHandler).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);

        for (int i = 0; i < methods.Length; i++)
        {
            MethodInfo method = methods[i];
            if (method.Name != "Handle" || method.ReturnType != typeof(void)) continue;

            ParameterInfo[] parameters = method.GetParameters();
            if (parameters.Length != 1) continue;

            Type eventType = parameters[0].ParameterType;
            if (eventType.IsInterface || eventType.IsAbstract || !typeof(IFlowEvent).IsAssignableFrom(eventType)) continue;

            if (_handlers.ContainsKey(eventType))
            {
                Stages.LogError(eventType.Name + "의 처리 메서드가 두 개 이상입니다.");
                continue;
            }

            Delegate handler = Delegate.CreateDelegate(typeof(Action<>).MakeGenericType(eventType), _eventHandler, method);
            _handlers[eventType] = (Action<IFlowEvent>)wrap.MakeGenericMethod(eventType).Invoke(null, new object[] { handler });
        }

        // 처리 메서드가 없는 이벤트를 초기화 때 알린다.
        Type[] types = typeof(GameFlowSystem).Assembly.GetTypes();
        for (int i = 0; i < types.Length; i++)
        {
            Type type = types[i];
            if (type.IsInterface || type.IsAbstract || !typeof(IFlowEvent).IsAssignableFrom(type)) continue;
            if (!_handlers.ContainsKey(type)) Stages.LogError(type.Name + "의 처리 메서드가 EventHandler.cs에 없습니다.");
        }
    }

    private static Action<IFlowEvent> Wrap<T>(Action<T> handler) where T : IFlowEvent
    {
        return flowEvent => handler((T)flowEvent);
    }

    // 이벤트를 쌓는다. 이벤트 처리 중이면 거부한다.
    public bool Enqueue(IFlowEvent flowEvent)
    {
        if (!IsInitialized || flowEvent == null) return false;

        if (_isProcessing)
        {
            Stages.LogError("이벤트 처리 중에는 새 이벤트를 발행할 수 없습니다: " + flowEvent.GetType().Name);
            return false;
        }

        _events.Enqueue(flowEvent);
        return true;
    }

    // 프레임 순서: 컷씬, 연출 → (게임플레이 중이면) 방 또는 마녀의 회전 결계 → 이벤트 처리 → 유닛과 자리 표시 배치
    public void Tick(float deltaTime)
    {
        if (!IsInitialized) return;
        if (Phase != GamePhase.Ready && Phase != GamePhase.Transitioning && Phase != GamePhase.Sequence && Phase != GamePhase.Playing && Phase != GamePhase.Cutscene) return;

        // ESC 일시정지: 진행, 컷씬, 연출이 모두 멈춘다. 쌓인 이벤트는 다시 열린 뒤 처리한다.
        if (Main.Instance.UI.IsMenuOpen) return;

        _clock += deltaTime;
        Transition.Tick(deltaTime, this);
        if (Phase == GamePhase.Sequence) Sequence.Tick(deltaTime, this);
        if (Phase == GamePhase.Cutscene) Cutscene.Tick(deltaTime, Main.Instance.Input.GetPlayer(0), Main.Instance.Input.GetPlayer(1), this);

        if (Phase == GamePhase.Playing)
        {
            GameInputSystem input = Main.Instance.Input;
            PlayerInput p1 = input.GetPlayer(0);
            PlayerInput p2 = input.GetPlayer(1);

            if (_hitstop > 0f) _hitstop -= deltaTime;
            else if (Mode == GameMode.Arcade) Arcade.Tick(deltaTime, p1, p2, this);
            else Story.Tick(deltaTime, p1, p2, this);
        }

        ProcessEvents();
        bool fog = Phase == GamePhase.Playing && Mode == GameMode.Campaign && Story.IsBoss;
        Transition.Screen?.SetFog(fog ? Story.FogCover : 0f, _clock);
        UpdateOverview();
        PlaceActors();
        PlaySounds();
        PlayCues();
        UpdateMood();
    }

    // 화면 후처리 분위기(GameLookHelper): 결계면 보라 비네트, 위험(광차 체력 1, 남은 시간 10초 이하)이면 붉은 맥박
    private void UpdateMood()
    {
        bool playing = Phase == GamePhase.Playing;
        bool boss = playing && Mode == GameMode.Campaign && Story.IsBoss;
        float danger = 0f;
        if (playing && Mode == GameMode.Campaign && Story.Playing)
        {
            if (Story.TimeLeft <= 10f) danger = 0.35f + 0.65f * (1f - Story.TimeLeft / 10f);
            int active = Run.ActiveSlot;
            if (active >= 0 && active < Run.SlotCount && Run.GetRule(active) is IRuleHud hud && hud.HealthMax > 0 && hud.Health == 1) danger = 1f;
        }
        else if (playing && Mode == GameMode.Arcade && Arcade.Phase == ArcadePhase.Play && Arcade.Clock <= 5f)
        {
            danger = 0.35f + 0.65f * (1f - Arcade.Clock / 5f);
        }

        Main.Instance.Camera.SetMood(boss, danger);
    }

    // 입력을 받는 칸 규칙의 연출 신호(큰 글자, 흔들림, 번쩍임, 멈춤, 플레이어 반응, 음악 낮춤). 다른 칸 신호는 버린다.
    private void PlayCues()
    {
        int active = Phase == GamePhase.Playing ? Run.ActiveSlot : -1;
        // 입력을 받는 칸 규칙이 정하는 카메라 자리(광차 방). 없으면 맵 기본 카메라
        IRuleCamera motion = active >= 0 && active < Run.SlotCount ? Run.GetRule(active) as IRuleCamera : null;
        if (motion != null && motion.OverridePose)
        {
            WorldPosition origin = Run.GetStage(active).Origin;
            WorldPosition eye = motion.Eye;
            WorldPosition target = motion.Target;
            Main.Instance.Camera.SetRulePose(true, new WorldPosition(origin.X + eye.X, origin.Y + eye.Y, origin.Z + eye.Z), new WorldPosition(origin.X + target.X, origin.Y + target.Y, origin.Z + target.Z), motion.Fov);
        }
        else Main.Instance.Camera.SetRulePose(false, default, default, 0f);
        // 결계 돌파 연출: 마녀 쪽으로 다가간다(프로토타입 push).
        if (Mode == GameMode.Campaign && Story.IsBoss && Story.FinalePush > 0f && Story.ActiveSector < Run.SlotCount)
        {
            WorldPosition origin = Run.GetStage(Story.ActiveSector).Origin;
            Main.Instance.Camera.SetPush(Story.FinalePush, new WorldPosition(origin.X, origin.Y + 1.9f, origin.Z + 4.1f));
        }
        else Main.Instance.Camera.SetPush(0f, default);

        for (int slot = 0; slot < Run.SlotCount; slot++)
        {
            if (!(Run.GetRule(slot) is IRuleCues source)) continue;

            _cues.Clear();
            source.DrainCues(_cues);
            if (slot != active) continue;

            for (int i = 0; i < _cues.Count; i++) PlayCue(_cues[i]);
        }
    }

    public void PlayCue(RuleCue cue)
    {
        switch (cue.Kind)
        {
            case RuleCueKind.Banner:
                Main.Instance.UI.Feed.ShowBanner(cue.Text, cue.Tone, cue.Time);
                break;
            case RuleCueKind.Shake:
                Main.Instance.Camera.Shake(cue.Amount, cue.Time);
                break;
            case RuleCueKind.Flash:
                Main.Instance.UI.Feed.Flash(cue.R, cue.G, cue.B, cue.Amount, cue.Time);
                break;
            case RuleCueKind.Hitstop:
                _hitstop = Math.Max(_hitstop, cue.Time);
                break;
            case RuleCueKind.Hurt:
                Main.Instance.Units.SetMood(cue.Player, FaceMood.Hurt, 0.7f);
                Main.Instance.Units.Pulse(cue.Player, true);
                break;
            case RuleCueKind.Act:
                Main.Instance.Units.Pulse(cue.Player, false);
                break;
            case RuleCueKind.Duck:
                Main.Instance.Audio.Duck(cue.Time);
                break;
            case RuleCueKind.Tint:
                Main.Instance.Camera.SetTint(cue.R, cue.G, cue.B, cue.Amount);
                break;
            case RuleCueKind.Shudder:
                Main.Instance.Camera.Shudder(cue.Time);
                break;
            case RuleCueKind.Kick:
                Main.Instance.Camera.Kick(cue.Amount > 0f ? cue.Amount : 1f);
                break;
            case RuleCueKind.Jolt:
                Main.Instance.Camera.Jolt(cue.Amount, cue.R, cue.G > 0.5f);
                break;
        }
    }

    // 입력을 받는 칸 규칙의 효과음과 광차 바퀴 소리를 낸다. 다른 칸에 쌓인 소리는 버린다.
    // 캠페인 방은 완료 횟수가 오르면 대장간 hit, 지하 감옥 door(프로토타입 진행 소리). 결계에서는 WitchHouse가 coin을 낸다.
    private void PlaySounds()
    {
        GameAudioSystem audio = Main.Instance.Audio;
        float wheels = 0f;
        int active = Phase == GamePhase.Playing ? Run.ActiveSlot : -1;

        for (int slot = 0; slot < Run.SlotCount; slot++)
        {
            if (!(Run.GetRule(slot) is IRuleSounds source)) continue;

            _sounds.Clear();
            source.DrainSounds(_sounds);
            if (slot != active) continue;

            for (int i = 0; i < _sounds.Count; i++) audio.Play(_sounds[i]);
            wheels = source.Wheels * (Story.IsBoss ? 0.78f : 1f);
        }

        audio.SetWheels(wheels);

    }

    // 방 소개 카드: 행동 키(0.3초 뒤부터)나 카드가 사라지면 시작한다. 그동안 방은 멈춰 있다.
    private void TickBrief(float deltaTime, PlayerInput p1, PlayerInput p2)
    {
        UIFeed feed = Main.Instance.UI.Feed;
        if (Run.OpeningLeft > 0f)
        {
            // 새 시안: 소개 카드 뒤 3·2·1을 1.2초에 세고 탑승!(광차)·시작!
            Run.OpeningLeft = Math.Max(0f, Run.OpeningLeft - deltaTime);
            int count = (int)Math.Ceiling(3f * Run.OpeningLeft / OpeningTime - 1e-4f);
            if (count > 0 && count != Run.OpeningShown)
            {
                Run.OpeningShown = count;
                feed.ShowBanner(count.ToString(), BannerTone.Normal, OpeningTime / 3f + 0.05f);
                Main.Instance.Audio.Play(SoundId.Count);
            }

            if (Run.OpeningLeft > 0f) return;

            Run.Briefing = false;
            feed.ShowBanner(Run.StageIndex == 0 ? "탑승!" : "시작!", BannerTone.Normal, 0.58f);
            Main.Instance.Audio.Play(SoundId.Go);
            Main.Instance.Input.ClearGameplay();
            return;
        }

        Run.BriefAge += deltaTime;
        bool skip = Run.BriefAge > 0.3f && (p1.Action || p2.Action);
        if (feed.IntroVisible && !skip) return;

        feed.HideIntro();
        Run.OpeningLeft = OpeningTime;
        Run.OpeningShown = 0;
        // 시작을 누른 키는 방에 넘기지 않는다.
        Main.Instance.Input.ClearGameplay();
    }

    private const float OpeningTime = 1.2f;

    // 규칙이 가진 액터 위치로 유닛을 옮기고, 입력을 받는 칸의 자리 표시를 그린다.
    private void PlaceActors()
    {
        GameUnitSystem units = Main.Instance.Units;
        for (int slot = 0; slot < Run.SlotCount; slot++)
        {
            IMinigameRule rule = Run.GetRule(slot);
            WorldPosition origin = Run.GetStage(slot).Origin;
            for (int i = 0; i < rule.ActorCount; i++)
            {
                WorldPosition local = rule.GetActor(i);
                units.Place(slot, i, new WorldPosition(origin.X + local.X, origin.Y + local.Y, origin.Z + local.Z));
            }

            _markers.Clear();
            if (slot == Run.ActiveSlot && Phase == GamePhase.Playing) rule.GetMarkers(_markers);
            Stages.ShowMarkers(slot, origin, _markers);

            // 3D 오브젝트는 연출 중에도 보인다(방이 멈춘 모습 그대로).
            _visuals.Clear();
            _arrows.Clear();
            _hitboxes.Clear();
            if (rule is IRuleVisuals visuals)
            {
                visuals.GetVisuals(_visuals);
                if (Mode == GameMode.Campaign && Story.IsBoss) BossVisuals(slot, rule);
                if (slot == Run.ActiveSlot && Phase == GamePhase.Playing && (Mode != GameMode.Campaign || Story.Playing))
                {
                    visuals.GetArrows(_arrows);
                    visuals.GetHitboxes(_hitboxes);
                }
            }

            Stages.ShowVisuals(slot, origin, _visuals);
            Stages.ShowArrows(slot, origin, _arrows);
            Stages.ShowHitboxes(slot, origin, _hitboxes);
        }

        // 스토리 원정의 안내 로그는 StoryFlow가 남긴다.
        IMinigameRule active = Phase == GamePhase.Playing && Mode == GameMode.Arcade ? Run.GetRule(Run.ActiveSlot) : null;
        string hint = active?.Hint;
        if (hint != null && hint != _lastHint) Stages.Log(hint + " · " + Arcade.PlayStatus);
        _lastHint = hint;
    }

    // 마녀의 회전 결계: 구역마다 뒤쪽에 떠 있는 마녀(말하거나 저주를 걸 때 크게 흔들림), 다 깬 구역은 바닥 봉인 문양
    private void BossVisuals(int slot, IMinigameRule rule)
    {
        float bob = (float)Math.Sin(_clock * 1.8f + slot) * 0.15f;
        bool casting = Story.Casting && slot == Story.ActiveSector;
        float pulse = casting ? 1f + 0.08f * (float)Math.Sin(_clock * 14f) : 1f;
        float sway = casting ? (float)Math.Sin(_clock * 9f) * 18f : (float)Math.Sin(_clock * 0.9f + slot) * 8f;
        _visuals.Add(new RuleVisual { Model = "boss_witch", Position = new WorldPosition(0f, 0.6f + bob, 4.1f), Scale = 2.3f * pulse, Yaw = 180f + sway, Pitch = casting ? -8f : 0f });

        _visuals.Add(new RuleVisual { Model = "@light_witch", Position = new WorldPosition(0f, 2f, 3.4f), Scale = casting ? 3.5f : 1.8f });

        if (rule.Complete >= rule.Needed)
            _visuals.Add(new RuleVisual { Model = "boss_seal", Position = new WorldPosition(0f, 0f, 0f), Scale = 1f, Yaw = _clock * 20f % 360f });
    }

    // 결계 전경: 진입 연출(TransitionFlow가 가린 동안)과 결계 회전 중(안개 속)에 카메라를 모형으로 돌린다.
    private void UpdateOverview()
    {
        Overview.Hide();
        if (Mode == GameMode.Campaign && Story.IsBoss)
        {
            float intro = Phase == GamePhase.Transitioning ? Transition.OverviewTime : -1f;
            float turn = Phase == GamePhase.Playing ? Story.OverviewTime : -1f;
            if (intro >= 0f) Overview.ForIntro(intro);
            else if (turn >= 0f) Overview.ForTurn(turn, Story.TurnFrom, Story.TurnTo);
        }

        CameraSystemOverview();
    }

    private void CameraSystemOverview()
    {
        GameCameraSystem camera = Main.Instance.Camera;
        if (Overview.Visible)
        {
            Overview.GetCamera(out WorldPosition target, out float distance);
            camera.ShowFree(target, WitchOverview.CameraPitch, distance, WitchOverview.CameraFov, GameRunHelper.OverviewSky);
            Stages.ShowVisuals(WitchOverview.Slot, WitchOverview.Origin, Overview.GetVisuals(Run, _clock));
            _overviewShown = true;
            return;
        }

        if (!_overviewShown) return;

        // 전경이 끝나면 정면 구역으로 카메라를 되돌린다(회전 끝의 구역 이동 이벤트와 같은 자리).
        _overviewShown = false;
        Stages.ShowVisuals(WitchOverview.Slot, WitchOverview.Origin, NoVisuals);
        int sector = Mode == GameMode.Campaign ? Story.ActiveSector : 0;
        if (sector < Run.SlotCount)
        {
            StageInfo stage = Run.GetStage(sector);
            camera.ShowSingle(stage.View, stage.Origin, stage.Sky);
        }
    }

    private void ProcessEvents()
    {
        _isProcessing = true;
        try
        {
            while (_events.Count > 0)
            {
                IFlowEvent flowEvent = _events.Dequeue();
                if (_handlers.TryGetValue(flowEvent.GetType(), out Action<IFlowEvent> handler))
                {
                    handler(flowEvent);
                }
                else
                {
                    Stages.LogError(flowEvent.GetType().Name + "의 처리 메서드가 없어 버립니다.");
                }
            }
        }
        finally
        {
            _isProcessing = false;
        }
    }

    // 게임(Main.Mode의 모드)을 처음부터 시작한다. 다음 Tick에서 처리된다.
    public void StartRun()
    {
        Enqueue(new RunStartRequestedEvent { KeepLosses = false });
    }

    // 진행 중인 런과 컷씬을 멈추고 생성물을 정리한다. 씬이 바뀔 때 Main이 호출한다.
    public void StopRun()
    {
        if (!IsInitialized) return;

        _events.Clear();
        Transition.Cancel();
        Sequence.Stop();
        Cutscene.Stop();
        Witch.Stop();
        Story.Stop();
        Arcade.Stop();
        Main.Instance.Audio.Stop();
        Main.Instance.Units.DespawnAll();
        Stages.DespawnAll();
        Run.Clear();
        Overview.Hide();
        _overviewShown = false;

        if (Phase == GamePhase.Playing || Phase == GamePhase.Transitioning || Phase == GamePhase.Sequence || Phase == GamePhase.Cutscene) Phase = GamePhase.Ready;
    }

    public void CompleteInitialization()
    {
        if (!IsInitialized) return;

        Phase = GamePhase.Ready;
    }

    public void BeginSceneChange()
    {
        if (!IsInitialized) return;

        Phase = GamePhase.ChangingScene;
    }

    public void CompleteSceneChange()
    {
        if (!IsInitialized || Phase != GamePhase.ChangingScene) return;

        Phase = GamePhase.Ready;
    }

    public void Shutdown()
    {
        if (!IsInitialized) return;

        _events.Clear();
        _handlers.Clear();
        _eventHandler = null;

        Witch.Stop();
        Sequence.Stop();
        Arcade.Stop();
        Run.Clear();
        Stages.DespawnAll();
        Transition.Shutdown();

        Phase = GamePhase.Stopped;
        IsInitialized = false;
    }
}
