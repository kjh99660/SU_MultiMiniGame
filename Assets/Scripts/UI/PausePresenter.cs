// ESC 일시정지 화면. 메뉴가 열리면 지금 방(구역)의 규칙과 게임 전체 규칙을 보여 준다.
// 메뉴가 열려 있는 동안 Flow(진행, 컷씬, 연출), 문구 타이머, 음악과 바퀴 소리가 멈춘다.
public sealed class PausePresenter : IPresenter
{
    private const string CampaignRules =
        "원정   폭주 광차 → 대장간 → 지하 감옥 → 마녀의 회전 결계. 시작할 때마다 신체 부위가 나뉘는 길이 달라져요\n" +
        "관문 시작   소개 카드에서 SPACE 또는 ENTER를 한 번 눌러요\n" +
        "관문 성공   두 사람이 돌려받을 신체 부위를 하나씩 골라요\n" +
        "관문 실패   부위 없이 다음 관문으로 가고, 한 사람이 변이해요. 변이가 있으면 다음 관문이 갈림길 보드로 바뀌어요\n" +
        "시간 정지   1P Q·왼쪽 SHIFT, 2P /·오른쪽 SHIFT. 5초 동안 멈춰요(남은 시간이 적으면 자동)\n" +
        "마녀의 회전 결계   세 구역을 모두 봉인하면 승리. 구역을 봉인할 때마다 부위를 하나씩 돌려받아요. 실패하면 결계 직전 상태로 재도전\n" +
        "결말   부위를 모두 돌려받으면 진 엔딩, 아니면 일반 엔딩";

    private const string ArcadeRules =
        "원정   무작위 관문 3개 → 최종전 「마녀의 역류」. 공용 체력 3\n" +
        "관문 실패   체력 −1 후 같은 관문을 다시 해요. 체력이 0이면 원정 종료\n" +
        "관문 돌파   점수와 금화. 1·2번째 관문 뒤에는 상점과 길목 이벤트(둘이 같은 것을 골라야 확정)\n" +
        "소모품   1 도깨비 돋보기(3초 정지와 힌트), 2 서리 모래시계(4초 감속)\n" +
        "최종전   마녀탄을 장치로 강화하고 금빛 박자에 1P SPACE, 2P ENTER로 반격. 3번 맞히면 승리";

    private const string Footer = "ESC  계속하기        M  소리 켜기/끄기        1P  WASD · SPACE        2P  방향키 · ENTER";

    private IUIView<PauseModel> _view;

    public void Initialize()
    {
        _view = Main.Instance.UI.Views?.Pause;
        UpdateRequest(UpdateType.All);
    }

    public void UpdateRequest(UpdateType type)
    {
        if (_view == null) return;
        if (type != UpdateType.All && type != UpdateType.MenuStateChanged) return;

        _view.Show(Build());
    }

    public void Shutdown()
    {
        _view = null;
    }

    public static PauseModel Build()
    {
        PauseModel model = default;
        GameUISystem ui = Main.Instance.UI;
        if (ui == null || !ui.IsMenuOpen) return model;

        model.Visible = true;
        model.Footer = Footer;
        GameFlowSystem flow = Main.Instance.Flow;
        if (flow == null || !flow.IsInitialized) return model;

        RunFlow run = flow.Run;
        if (flow.Mode == GameMode.Arcade)
        {
            ArcadeFlow arcade = flow.Arcade;
            model.Rules = ArcadeRules;
            if (!arcade.IsActive && run.SlotCount == 0) return model;

            model.Room = (arcade.IsBoss ? "최종전 · " : "관문 " + arcade.Stage + " · ") + arcade.RoomName;
            ArcadeGame game = arcade.Current;
            model.Verb = game != null ? game.Verb : "마녀탄을 지나온 관문 장치로 강화하고, 금빛 박자에 함께 반격하세요.";
            model.Sword = game != null ? "1P   " + game.Sword : "1P   장치 조작  ·  금빛 박자에 SPACE";
            model.Wand = game != null ? "2P   " + game.Wand : "2P   장치 조작  ·  금빛 박자에 ENTER";
            model.Hint = run.GetRule(0)?.Hint;
            return model;
        }

        model.Rules = CampaignRules;
        if (run.SlotCount == 0) return model;

        IMinigameRule rule = run.GetRule(flow.Story.ActiveSector);
        if (rule == null) return model;

        model.Room = (flow.Story.IsBoss ? "마녀의 회전 결계 · 정면 구역 · " : flow.Story.CycleLabel + " · ") + rule.Name;
        model.Icon = RunFlow.IconOf(rule);
        if (rule is IRuleBrief brief)
        {
            model.Verb = Steps(brief.Verb);
            model.Sword = brief.Sword;
            model.Wand = brief.Wand;
        }

        model.Hint = rule.Hint;
        return model;
    }

    // 규칙 설명을 문장마다 번호를 붙인 단계로 나눈다(ESC 규칙 화면).
    public static string Steps(string verb)
    {
        if (string.IsNullOrEmpty(verb)) return verb;

        System.Collections.Generic.List<string> steps = new System.Collections.Generic.List<string>();
        System.Text.StringBuilder current = new System.Text.StringBuilder();
        for (int i = 0; i < verb.Length; i++)
        {
            char c = verb[i];
            // 줄바꿈은 문장 끝으로 본다(소개 문구는 한 문장마다 줄을 바꿔 둔다).
            if (c == '\n')
            {
                string done = current.ToString().Trim();
                if (done.Length > 0) steps.Add(done);
                current.Clear();
                continue;
            }

            current.Append(c);
            bool end = (c == '.' || c == '!' || c == '?') && (i + 1 >= verb.Length || verb[i + 1] == ' ');
            if (!end) continue;

            string line = current.ToString().Trim();
            if (line.Length > 0) steps.Add(line);
            current.Clear();
        }

        string rest = current.ToString().Trim();
        if (rest.Length > 0) steps.Add(rest);
        if (steps.Count <= 1) return verb;

        for (int i = 0; i < steps.Count; i++) steps[i] = (i + 1) + ". " + steps[i];
        return string.Join("\n", steps);
    }
}
