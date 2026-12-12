using System;

// 결계 전경 화면. 매 프레임 Flow의 WitchOverview와 WitchHouse를 읽어 OverviewModel을 만든다.
public sealed class OverviewPresenter : IPresenter
{
    private static readonly string[] WardTitles = { "마녀의 결계", "마녀의 반격", "마녀의 격노" };
    private static readonly string[] Names = { "광산", "대장간", "지하 감옥" };
    private static readonly string[] Icons = { "cart", "forge", "prison" };

    private IUIView<OverviewModel> _view;
    private readonly float[] _x = new float[RunFlow.RoomCount];
    private readonly float[] _y = new float[RunFlow.RoomCount];
    private readonly string[] _text = new string[RunFlow.RoomCount];
    private readonly bool[] _lit = new bool[RunFlow.RoomCount];
    private readonly bool[] _done = new bool[RunFlow.RoomCount];

    public void Initialize()
    {
        _view = Main.Instance.UI.Views?.Overview;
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

    private OverviewModel Build()
    {
        OverviewModel model = default;
        GameFlowSystem flow = Main.Instance.Flow;
        if (flow == null || !flow.IsInitialized) return model;

        WitchOverview overview = flow.Overview;
        if (!overview.Visible || overview.UIAlpha <= 0f) return model;

        RunFlow run = flow.Run;
        StoryFlow story = flow.Story;
        int bossNeeded = story.IsBoss ? story.Boss.Needed : RunFlow.BossNeeded;
        int cleared = 0;
        int pointed = overview.Pointed;
        for (int i = 0; i < RunFlow.RoomCount; i++)
        {
            IMinigameRule rule = i < run.SlotCount ? run.GetRule(i) : null;
            int needed = rule != null ? rule.Needed : bossNeeded;
            int complete = rule != null ? Math.Min(rule.Complete, needed) : 0;
            _done[i] = story.IsBoss ? story.Boss.Sectors[i].Sealed : complete >= needed;
            if (_done[i]) cleared++;
            _lit[i] = i == pointed;
            _text[i] = (rule != null ? rule.Name : Names[i]) + "  " + complete + "/" + needed + (_done[i] ? " ✓" : "");
            if (!overview.Project(overview.LabelPoint(i), out _x[i], out _y[i]))
            {
                _x[i] = -1f;
                _y[i] = -1f;
            }
        }

        model.Visible = true;
        model.Alpha = overview.UIAlpha;
        if (overview.Intro)
        {
            model.Title = "최종전";
            model.Subtitle = "마녀의 회전 결계 · 세 구역에서 " + bossNeeded + "번씩 성공하세요";
            model.Time = "남은 시간 <color=#FFD84A>" + story.TimeLeft.ToString("0") + "초</color>";
        }
        else
        {
            int to = overview.TurnTo >= 0 && overview.TurnTo < Names.Length ? overview.TurnTo : pointed;
            // 새 시안: 깬 구역 수에 따라 마녀의 결계 → 마녀의 반격 → 마녀의 격노
            model.Title = cleared < WardTitles.Length ? WardTitles[cleared] : "결계 붕괴";
            model.Subtitle = "결계 회전 · 마녀가 다음 구역을 가리켜요 · " + Names[to];
            model.Time = "남은 시간 <color=#FFD84A>" + story.TimeLeft.ToString("0.0") + "초</color>";
        }

        // 보석 그림판(gem_count): 깬 구역 수
        model.Gems = "× " + cleared;
        model.PlateX = _x;
        model.PlateY = _y;
        model.PlateText = _text;
        model.PlateIcon = Icons;
        model.PlateLit = _lit;
        model.PlateDone = _done;
        return model;
    }
}
