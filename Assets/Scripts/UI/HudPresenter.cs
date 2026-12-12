using System;

// HUD. 매 프레임 Flow와 Data를 읽어 HudModel을 만든다.
public sealed class HudPresenter : IPresenter
{
    private IUIView<HudModel> _view;

    public void Initialize()
    {
        _view = Main.Instance.UI.Views?.Hud;
        UpdateRequest(UpdateType.All);
    }

    public void UpdateRequest(UpdateType type)
    {
        if (_view == null) return;
        if (type != UpdateType.All && type != UpdateType.Frame) return;

        _view.Show(Build());
    }

    public void Shutdown()
    {
        _view = null;
    }

    public static HudModel Build()
    {
        HudModel model = default;
        GameFlowSystem flow = Main.Instance.Flow;
        if (flow == null || !flow.IsInitialized || flow.Run.SlotCount == 0) return model;
        // 연출과 컷씬 중에는 단계가 이미 넘어가 있어 숨긴다(그동안은 큰 글자와 말풍선만 보인다).
        if (flow.Phase != GamePhase.Playing) return model;
        // 결계 전경을 보는 동안은 전경 화면(OverviewView)이 대신한다.
        if (flow.Overview.Visible) return model;

        model.Visible = true;
        model.Course = -1f;
        model.TurnFill = -1f;
        model.GuideSlot = -1;
        model.CourseMarks = Marks;
        RunFlow run = flow.Run;

        if (flow.Mode == GameMode.Arcade)
        {
            ArcadeFlow arcade = flow.Arcade;
            IMinigameRule rule = run.GetRule(0);
            string tag = arcade.IsBoss ? "최종전" : "관문 " + arcade.Stage + "/" + ArcadeFlow.StageCount;
            model.Title = tag + " · " + arcade.RoomName;
            model.Progress = rule != null ? "목표 " + Math.Min(rule.Complete, rule.Needed) + "/" + rule.Needed : null;
            model.Time = FormatTime(arcade.Clock);
            model.TimeLow = arcade.Clock <= 5f;
            model.Status = arcade.Status;
            model.Hint = arcade.Phase == ArcadePhase.Play || arcade.Phase == ArcadePhase.Practice ? rule?.Hint : null;
            if (rule != null) Score(ref model, rule);
            Keys(ref model);
            return model;
        }

        // 스토리 원정: 판정은 기획 패키지(StoryFlow.Journey)가 한다.
        StoryFlow story = flow.Story;
        int front = story.ActiveSector;
        IMinigameRule current = run.GetRule(front);
        // 좌상단 제목: 미니게임 이름만(2026-12-12)
        model.Title = current != null ? current.Name : story.RoomTitle(run);
        model.Progress = current != null ? (story.IsBoss ? "이 구역 " : "완료 ") + Math.Min(current.Complete, current.Needed) + "/" + current.Needed : null;
        model.Sectors = story.Sectors(run);
        model.Time = FormatTime(story.TimeLeft);
        model.TimeLow = story.TimeLeft <= 10f;
        model.Status = story.StatusLine;
        model.Hint = story.Playing ? current?.Hint : null;
        model.TurnFill = story.TurnFill;
        if (current != null) Score(ref model, current);
        if (story.Playing && current is IRuleGuide guide) Guide(ref model, guide, front);
        if (story.WebRoom) Web(ref model, story, current);
        Keys(ref model);
        return model;
    }

    private static readonly float[] Marks = new float[8];

    // 점수판(완료 횟수)과 광차 그림 HUD(체력 하트, 코스 진행 막대)
    private static void Score(ref HudModel model, IMinigameRule rule)
    {
        model.Done = Math.Min(rule.Complete, rule.Needed);
        model.Needed = rule.Needed;
        if (!(rule is IRuleHud hud)) return;

        model.Health = hud.Health;
        model.HealthMax = hud.HealthMax;
        model.Course = hud.Course;
        model.CourseMarkCount = Math.Min(Marks.Length, hud.CourseMarkCount);
        for (int i = 0; i < model.CourseMarkCount; i++) Marks[i] = hud.CourseMark(i);
    }

    // 튜토리얼 배지와 계기판 문구
    private static void Guide(ref HudModel model, IRuleGuide guide, int slot)
    {
        model.GuideSlot = slot;
        model.GuideKey1 = guide.GuideKey(0);
        model.GuideKey2 = guide.GuideKey(1);
        model.GuideIcon = guide.GuideIcon;
        model.GuideBreak = guide.GuideBreak;
        model.GuideLesson = guide.GuideLesson;
        model.GuideAbove = guide.GuideAbove;
        model.RideLabel = guide.RideLabel;
        model.Feedback = guide.Feedback;
        model.FeedbackDanger = guide.FeedbackDanger;
    }

    // 기획 웹 빌드 화면(첫 관문)
    private static readonly string[] Crests = { "rail", "anvil", "key", "ward" };

    private static void Web(ref HudModel model, StoryFlow story, IMinigameRule rule)
    {
        CoopHell.Expedition journey = story.Journey;
        model.Web = true;
        model.WebStage = Math.Max(0, Math.Min(3, story.IsBoss ? 3 : journey.Gate));
        string left = journey.Form(0);
        string right = journey.Form(1);
        model.Name1 = FormTools.Name(left);
        model.Name2 = FormTools.Name(right);
        CoopHell.Body body = journey.Body;
        CoopHell.Part[] parts = StoryFlow.Rules.parts;
        model.PartCount = parts.Length;
        for (int i = 0; i < parts.Length; i++)
        {
            if (body.Has(0, parts[i].id)) model.Parts1 |= 1 << i;
            if (body.Has(1, parts[i].id)) model.Parts2 |= 1 << i;
        }

        // 웹 계기판에는 운행 단계가 늘 있다(시작 전에는 탑승).
        if (string.IsNullOrEmpty(model.RideLabel) && rule is IRuleGuide guide) model.RideLabel = guide.RideLabel;
        model.Count = story.Countdown;

        if (!story.AtGate || story.Gate == null) return;

        IRuleBrief brief = rule as IRuleBrief;
        model.Gate = true;
        model.GateTitle = rule != null ? rule.Name : story.RoomTitle(Main.Instance.Flow.Run);
        model.GateSub = "같은 방향 · 함께 도약";
        model.GateCrest = Crests[model.WebStage];
        model.GatePreview = model.WebStage == 0 ? "web_gate_preview_cart" : null;
        model.GateVerb = brief?.Verb;
        model.GateRole1 = FormTools.Name(left) + " " + RoleVerb(left, 0) + " · 함께 이동/점프";
        model.GateRole2 = FormTools.Name(right) + " " + RoleVerb(right, 1) + " · 함께 이동/점프";
        model.GateKey1 = "SPACE 꾹";
        model.GateKey2 = "ENTER 꾹";
        model.GateFill1 = (float)story.Gate.Fill[0];
        model.GateFill2 = (float)story.Gate.Fill[1];
        model.GateUnlocked = story.Gate.Unlocked;
        // 소개 카드 동안은 계기판·배지 없이 틀만
        model.RideLabel = null;
        model.Feedback = null;
        model.GuideKey1 = model.GuideKey2 = null;
    }

    // 웹 gateRoles 첫 관문: "검 베기", "지팡이 사격"
    private static string RoleVerb(string form, int player)
    {
        if (form == "sword") return "베기";
        if (form == "wand") return "사격";
        return player == 0 ? "공격" : "사격";
    }

    // 힌트에 SPACE·ENTER가 있으면 그 키 표시를 켠다.
    private static void Keys(ref HudModel model)
    {
        string hint = model.Hint;
        model.SpaceKey = hint != null && hint.Contains("SPACE");
        model.EnterKey = hint != null && hint.Contains("ENTER");
    }

    private static string Sectors(RunFlow run, int front)
    {
        string text = "";
        for (int i = 0; i < run.SlotCount && i < RunFlow.RoomCount; i++)
        {
            IMinigameRule rule = run.GetRule(i);
            string mark = i == front ? "▶ " : "   ";
            string state = rule == null ? "" : Math.Min(rule.Complete, rule.Needed) + "/" + rule.Needed;
            if (rule != null && rule.Complete >= rule.Needed) state += " ✓";
            text += (i > 0 ? "    " : "") + mark + RunFlow.StageNames[i] + " " + state;
        }

        return text;
    }

    public static string FormatTime(float seconds)
    {
        int total = (int)Math.Ceiling(Math.Max(0f, seconds));
        return total / 60 + ":" + (total % 60).ToString("00");
    }
}
