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
            model.Player1 = "1P 검";
            model.Player2 = "2P 지팡이";
            Keys(ref model);
            return model;
        }

        if (run.IsBoss)
        {
            WitchHouse witch = flow.Witch;
            IMinigameRule front = run.GetRule(witch.Sector);
            model.Title = "마녀의 회전 결계 · " + (front != null ? front.Name : RunFlow.StageNames[witch.Sector]);
            model.Progress = front != null ? "이 구역 " + Math.Min(front.Complete, front.Needed) + "/" + front.Needed : null;
            model.Sectors = Sectors(run, witch.Sector) + TurnBar(witch.NextTurnIn(run), witch.TurnSpan);
            model.Time = FormatTime(witch.TimeLeft);
            model.TimeLow = witch.TimeLeft <= 10f;
            model.Hint = flow.Phase == GamePhase.Playing && witch.Phase == WitchPhase.Active ? front?.Hint : null;
        }
        else
        {
            IMinigameRule rule = run.GetRule(0);
            model.Title = (run.StageIndex + 1) + "번째 방 · " + (rule != null ? rule.Name : RunFlow.StageNames[run.StageIndex]);
            model.Progress = rule != null ? "완료 " + Math.Min(rule.Complete, rule.Needed) + "/" + rule.Needed : null;
            model.Time = FormatTime(run.TimeLeft);
            model.TimeLow = run.TimeLeft <= 10f;
            model.Hint = flow.Phase == GamePhase.Playing ? rule?.Hint : null;
        }

        PlayerData[] players = Main.Instance.Data.Players;
        model.Player1 = PlayerText(players, 0);
        model.Player2 = PlayerText(players, 1);
        Keys(ref model);
        return model;
    }

    // 힌트에 SPACE·ENTER가 있으면 그 키 표시를 켠다.
    private static void Keys(ref HudModel model)
    {
        string hint = model.Hint;
        model.SpaceKey = hint != null && hint.Contains("SPACE");
        model.EnterKey = hint != null && hint.Contains("ENTER");
    }

    // 결계 다음 회전까지 남은 시간 막대. 돌 곳이 없으면(다른 구역을 다 깸) 빈 문자열
    private static string TurnBar(float left, float span)
    {
        if (left < 0f || span <= 0f) return "";

        const int Cells = 10;
        int filled = (int)Math.Ceiling(Math.Min(1f, left / span) * Cells);
        return "   다음 회전 " + new string('■', filled) + new string('□', Cells - filled) + " " + Math.Ceiling(left) + "초";
    }

    private static string PlayerText(PlayerData[] players, int index)
    {
        if (players == null || index >= players.Length) return null;

        PlayerData player = players[index];
        FormDefinition form = player.Form;
        return (index + 1) + "P " + (form != null ? form.Name : player.FormId) + " · 강화 +" + player.Level;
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
